using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.BreakoutScanner
{
    /// <summary>
    /// Agent 13 (pipeline) — Breakout Context Agent.
    ///
    /// Runs the SAME breakout/breakdown trigger logic used by the standalone
    /// universe-wide Breakout Scanner, but scoped to the single stock currently
    /// being analyzed by the per-stock research pipeline. This tells the
    /// Critic and Portfolio agents whether the stock's price is, right now,
    /// sitting at a live technical trigger level — a distinct, time-sensitive
    /// signal that's different from the Technical Agent's general trend/RSI read.
    ///
    /// Deliberately AI-free and fast: it's a direct technical computation,
    /// not a narrative judgement, so it doesn't depend on the AI model
    /// selection and can't be slowed down or blocked by an AI provider issue.
    ///
    /// IMPORTANT — same caveat as the standalone scanner: this is a technical
    /// pattern match, not a guarantee. A "neutral" result here (no breakout
    /// happening right now) is the normal, expected outcome most days.
    /// </summary>
    public class BreakoutContextAgent : BaseAgent
    {
        private readonly IBreakoutScannerAgent _scanner;

        public override AgentType AgentType   => AgentType.BreakoutScanner;
        public override string    DisplayName => "Breakout Context Agent";

        public BreakoutContextAgent(
            IDataIngestionService        ds,
            IAzureFoundryService         fs,
            IBreakoutScannerAgent        scanner,
            ILogger<BreakoutContextAgent> l)
            : base(ds, fs, l)
        {
            _scanner = scanner;
        }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            var outcome = await _scanner.EvaluateTickerAsync(ticker, ct);

            switch (outcome.Outcome)
            {
                case TickerScanOutcome.FetchFailed:
                    // Genuine data failure — let the rest of the pipeline's data
                    // validation stage be the source of truth for this; here we
                    // just report neutrally rather than penalising the stock.
                    return new AgentResult
                    {
                        Score   = 50,
                        Summary = $"Could not evaluate live breakout context for {ticker} — price/technical data unavailable.",
                        Bullets = new List<string> { "Breakout check skipped — no usable price/technical data" }
                    };

                case TickerScanOutcome.NoSignal:
                    // The normal, common case — no penalty either direction.
                    return new AgentResult
                    {
                        Score   = 50,
                        Summary = $"{ticker} is not currently at a live breakout or breakdown level. " +
                                   "No immediate technical trigger either direction right now.",
                        Bullets = new List<string>
                        {
                            "No fresh breakout above resistance or breakdown below support detected today",
                            "This is the expected, common state — most stocks aren't breaking out on any given day"
                        }
                    };

                case TickerScanOutcome.Candidate:
                    var c = outcome.Candidate!;
                    bool bullish = c.Direction == BreakoutDirection.BullishBreakout;

                    var bullets = new List<string>
                    {
                        bullish
                            ? $"🟢 Live bullish breakout: price ₹{c.CurrentPrice:N2} cleared resistance ₹{c.TriggerLevel:N2} (+{c.BreakoutPercent:F1}%)"
                            : $"🔴 Live bearish breakdown: price ₹{c.CurrentPrice:N2} broke support ₹{c.TriggerLevel:N2} (-{c.BreakoutPercent:F1}%)",
                        $"Signal strength {c.SignalScore}/100 — volume {c.VolumeRatio:F1}x avg, " +
                        $"MACD {(c.MacdConfirms ? "confirms" : "doesn't confirm")}, " +
                        $"trend {(c.TrendConfirms ? "confirms" : "doesn't confirm")}",
                        $"Suggested stop-loss ₹{c.SuggestedStopLoss:N2} · measured-move target ₹{c.SuggestedTarget:N2}"
                    };
                    bullets.AddRange(c.Evidence);

                    // Map the scanner's 0-100 signal strength onto this agent's score.
                    // A confirmed bullish breakout raises the score (supports the bull
                    // case); a confirmed bearish breakdown lowers it (supports the bear
                    // case) — the direction matters here, not just "a breakout exists".
                    int score = bullish
                        ? Clamp(50 + (c.SignalScore - 50) / 2)   // bullish breakout nudges score up
                        : Clamp(50 - (c.SignalScore - 50) / 2);  // bearish breakdown nudges score down

                    var summary = bullish
                        ? $"{ticker} is in a live bullish breakout right now (signal strength {c.SignalScore}/100), " +
                          $"adding a timing tailwind on top of the fundamental/valuation thesis."
                        : $"{ticker} is in a live bearish breakdown right now (signal strength {c.SignalScore}/100), " +
                          $"a timing headwind worth weighing against the fundamental/valuation thesis.";

                    return new AgentResult
                    {
                        Score   = score,
                        Summary = summary,
                        Bullets = bullets,
                        Details = new Dictionary<string, object>
                        {
                            ["direction"]     = c.Direction.ToString(),
                            ["signal_score"]  = c.SignalScore,
                            ["trigger_level"] = c.TriggerLevel,
                            ["stop_loss"]     = c.SuggestedStopLoss,
                            ["target"]        = c.SuggestedTarget
                        }
                    };

                default:
                    return new AgentResult { Score = 50, Summary = "Breakout context unavailable.", Bullets = new List<string>() };
            }
        }
    }
}
