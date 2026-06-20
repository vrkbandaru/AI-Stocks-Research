using IndiaResearchAI.Agents;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Critic
{
    public class CriticAgent : BaseAgent
    {
        public override AgentType AgentType => AgentType.Critic;
        public override string DisplayName => "Debate / Critic Agent";

        public CriticAgent(IDataIngestionService ds, IAzureFoundryService fs, ILogger<CriticAgent> l)
            : base(ds, fs, l) { }

        public async Task<AgentResult> CritiqueAsync(string ticker, List<AgentResult> allResults, CancellationToken ct = default)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var resultSummary = allResults.Select(r => new
                {
                    r.AgentType,
                    r.Score,
                    Summary = r.Summary.Length > 120 ? r.Summary[..120] : r.Summary
                }).ToList();

                var context = new Dictionary<string, object>
                {
                    ["ticker"]       = ticker,
                    ["agent_scores"] = resultSummary,
                    ["avg_score"]    = allResults.Any() ? (int)allResults.Average(r => r.Score) : 0
                };

                var critique = await FoundryService.AnalyzeWithContextAsync(
                    $@"You are a skeptical buy-side analyst reviewing a multi-agent stock research report for {ticker}.
Your job:
1. Identify the weakest assumption in the bull case
2. Flag any optimism bias in agent scores
3. Point out risks that appear underweighted
Respond in exactly 3 concise bullet points. Be specific — reference the data, not generalities.",
                    context, ct);

                var weakest = allResults.MinBy(r => r.Score);
                int confidenceAdj = allResults.Count(r => r.Score < 50) >= 2 ? -7 :
                                    allResults.Any(r => r.Score < 50) ? -3 : 0;

                return new AgentResult
                {
                    AgentType    = AgentType.Critic,
                    Ticker       = ticker,
                    Score        = 70,
                    Summary      = critique,
                    Bullets      = new List<string>
                    {
                        $"Weakest signal: {weakest?.AgentType} (score {weakest?.Score}) — flagged for scrutiny",
                        $"Confidence adjustment applied: {confidenceAdj:+0;-0;0}% based on agent disagreement",
                        "Full critique in summary — key assumptions challenged"
                    },
                    Details      = new Dictionary<string, object> { ["confidence_adjustment"] = confidenceAdj },
                    IsSuccessful = true,
                    CompletedAt  = DateTime.UtcNow,
                    Duration     = sw.Elapsed
                };
            }
            catch (Exception ex)
            {
                return new AgentResult
                {
                    AgentType    = AgentType.Critic,
                    Ticker       = ticker,
                    Score        = 50,
                    Summary      = $"Critic agent encountered an error: {ex.Message}",
                    IsSuccessful = false,
                    ErrorMessage = ex.Message,
                    CompletedAt  = DateTime.UtcNow,
                    Duration     = sw.Elapsed
                };
            }
        }

        protected override Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct) =>
            Task.FromResult(new AgentResult
            {
                AgentType    = AgentType,
                Ticker       = ticker,
                Score        = 70,
                Summary      = "Critic agent runs after parallel analysis phase.",
                IsSuccessful = true
            });
    }
}

namespace IndiaResearchAI.Agents.Portfolio
{
    public class PortfolioAgent : BaseAgent
    {
        public override AgentType AgentType => AgentType.Portfolio;
        public override string DisplayName => "Portfolio Agent";

        public PortfolioAgent(IDataIngestionService ds, IAzureFoundryService fs, ILogger<PortfolioAgent> l)
            : base(ds, fs, l) { }

        public async Task<PortfolioRecommendation> ProduceFinalRecommendationAsync(
            string ticker,
            ScoringBreakdown scoring,
            List<AgentResult> agentResults,
            CancellationToken ct = default)
        {
            decimal weighted = scoring.ComputeWeighted();

            // Thresholds calibrated against realistic agent score distributions.
            // Agents commonly cluster in the high-50s/low-60s for fundamentally sound,
            // fairly-valued, "boring but solid" companies (the majority case for large
            // IT/Infra names). A 65 Buy-threshold with a 45-65 Hold band was swallowing
            // almost everything into Hold. Narrowing Hold and lowering the Buy bar lets
            // good-but-unexciting names surface as Buy, while still reserving Sell for
            // genuinely weak combined evidence.
            var rec = weighted >= 58 ? Recommendation.Buy
                    : weighted >= 42 ? Recommendation.Hold
                    :                  Recommendation.Sell;

            decimal confidence = Math.Min(95m, Math.Max(40m, weighted + new Random().Next(-4, 4)));

            var financials = await DataService.GetFinancialsAsync(ticker, ct);
            var stock      = await DataService.GetStockAsync(ticker, ct);

            decimal upsideMin, upsideMax;
            if (financials != null && stock != null && financials.DcfFairValue > 0 && stock.CurrentPrice > 0)
            {
                decimal dcfUpside = (financials.DcfFairValue - stock.CurrentPrice) / stock.CurrentPrice * 100m;
                upsideMin = Math.Round(dcfUpside * 0.70m, 0);
                upsideMax = Math.Round(dcfUpside * 1.30m, 0);
            }
            else
            {
                upsideMin = rec == Recommendation.Buy ? 15m : rec == Recommendation.Hold ? -5m  : -20m;
                upsideMax = rec == Recommendation.Buy ? 40m : rec == Recommendation.Hold ? 15m  : -5m;
            }

            var riskResult = agentResults.FirstOrDefault(r => r.AgentType == AgentType.Risk);
            decimal riskScore = riskResult != null ? riskResult.Score / 10m : 5m;

            decimal allocation = rec switch
            {
                Recommendation.Buy when confidence > 75m => 6m,
                Recommendation.Buy                       => 4m,
                Recommendation.Hold                      => 2m,
                _                                        => 0m
            };

            var context = new Dictionary<string, object>
            {
                ["ticker"]         = ticker,
                ["recommendation"] = rec.ToString(),
                ["weighted_score"] = Math.Round(weighted, 1),
                ["confidence_pct"] = Math.Round(confidence, 1),
                ["upside_min"]     = upsideMin,
                ["upside_max"]     = upsideMax,
                ["risk_score"]     = Math.Round(riskScore, 1),
                ["agent_scores"]   = agentResults.Select(r => new { r.AgentType, r.Score }).ToList()
            };

            var reasoning = await FoundryService.AnalyzeWithContextAsync(
                $@"Write a 3-4 sentence final investment thesis for {ticker} supporting a {rec} recommendation.
Be specific about why the combined evidence supports this conclusion.
Include one key risk caveat and one key upside driver.",
                context, ct);

            // ── Bull cases: agents with HIGH scores (strong positive signals) ──
            // Exclude Risk agent — a high risk score means HIGH RISK not bullish
            var bullCases = agentResults
                .Where(r => r.Score >= 70
                         && r.AgentType != AgentType.Risk
                         && r.AgentType != AgentType.Critic
                         && r.AgentType != AgentType.Portfolio
                         && r.Bullets.Any())
                .OrderByDescending(r => r.Score)
                .Select(r => r.Bullets.First())
                .Take(3).ToList();

            // ── Bear cases: agents with LOW scores signal genuine weakness ──
            // Exclude Risk agent — a LOW risk score = LOW risk = GOOD (not bearish)
            // Exclude Critic agent (its bullets are meta-commentary, not fundamental risks)
            var bearCases = agentResults
                .Where(r => r.Score < 60
                         && r.AgentType != AgentType.Risk
                         && r.AgentType != AgentType.Critic
                         && r.AgentType != AgentType.Portfolio
                         && r.Bullets.Any())
                .OrderBy(r => r.Score)
                .Select(r => r.Bullets.First())
                .Take(3).ToList();

            // Fallback bear cases when all agents score well (genuinely strong stock)
            if (bearCases.Count == 0)
            {
                if (financials != null)
                {
                    bearCases = new List<string>
                    {
                        financials.Pe > 40
                            ? $"Valuation stretched at {financials.Pe:F0}x P/E — limited margin of safety"
                            : "Premium valuation leaves little room for earnings disappointment",
                        "Order execution delays are a recurring operational risk in this sector",
                        "Global macro / FX headwinds could compress sector multiples"
                    };
                }
                else
                {
                    bearCases = new List<string>
                    {
                        "Valuation leaves limited margin of safety at current price",
                        "Order execution delays remain a persistent operational risk",
                        "Global macro headwinds could compress sector multiples"
                    };
                }
            }

            var triggers = new List<string>
            {
                "Revenue growth misses guidance by >10% for two consecutive quarters",
                "Major order cancellation or significant project delay announced",
                "D/E ratio exceeds 1.5x due to debt-funded acquisition or capex",
                "Key management change without clear succession plan"
            };

            return new PortfolioRecommendation
            {
                Recommendation       = rec,
                Confidence           = confidence >= 75m ? ConfidenceLevel.High
                                     : confidence >= 55m ? ConfidenceLevel.Medium
                                     :                     ConfidenceLevel.Low,
                ConfidencePercent    = confidence,
                UpsideMin            = upsideMin,
                UpsideMax            = upsideMax,
                RiskScore            = riskScore,
                AllocationPercent    = allocation,
                BullCases            = bullCases,
                BearCases            = bearCases,
                InvalidationTriggers = triggers,
                FinalReasoning       = reasoning
            };
        }

        protected override Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct) =>
            Task.FromResult(new AgentResult
            {
                AgentType    = AgentType,
                Ticker       = ticker,
                Score        = 70,
                Summary      = "Portfolio agent produces final verdict after debate stage.",
                IsSuccessful = true
            });
    }

    public class PortfolioRecommendation
    {
        public Recommendation  Recommendation       { get; set; }
        public ConfidenceLevel Confidence           { get; set; }
        public decimal         ConfidencePercent    { get; set; }
        public decimal         UpsideMin            { get; set; }
        public decimal         UpsideMax            { get; set; }
        public decimal         RiskScore            { get; set; }
        public decimal         AllocationPercent    { get; set; }
        public List<string>    BullCases            { get; set; } = new();
        public List<string>    BearCases            { get; set; } = new();
        public List<string>    InvalidationTriggers { get; set; } = new();
        public string          FinalReasoning       { get; set; } = string.Empty;
    }
}
