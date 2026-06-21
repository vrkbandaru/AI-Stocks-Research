using System.Collections.Concurrent;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.BreakoutScanner
{
    /// <summary>
    /// Agent 13 — Breakout Scanner Agent.
    ///
    /// Screens a universe of stocks for two symmetric technical setups:
    ///   • Bullish breakout  — price closes above recent resistance, confirmed by
    ///     above-average volume, bullish MACD, and price above key moving averages.
    ///   • Bearish breakdown — price closes below recent support, confirmed by
    ///     above-average volume, bearish MACD, and price below key moving averages.
    ///
    /// IMPORTANT — this is a technical pattern screen, not a guarantee. Every
    /// candidate is returned with the specific confirming/contradicting evidence
    /// so the strength of the signal is visible, never a bare "buy this" label.
    /// Breakouts can fail (false breakouts are common); the suggested stop-loss
    /// on every candidate exists specifically to manage that risk.
    /// </summary>
    public class BreakoutScannerAgent : IBreakoutScannerAgent
    {
        private readonly IDataIngestionService _dataService;
        private readonly ILogger<BreakoutScannerAgent> _logger;

        public BreakoutScannerAgent(
            IDataIngestionService dataService,
            ILogger<BreakoutScannerAgent> logger)
        {
            _dataService = dataService;
            _logger      = logger;
        }

        public async Task<BreakoutScanResult> ScanAsync(
            List<string>? tickers = null,
            int minSignalScore = 60,
            IProgress<(int done, int total)>? progress = null,
            CancellationToken ct = default)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            var universe = tickers != null && tickers.Any()
                ? tickers
                : await _dataService.GetScanUniverseAsync(ct);

            var bullish  = new ConcurrentBag<BreakoutCandidate>();
            var bearish  = new ConcurrentBag<BreakoutCandidate>();
            var failed   = 0;
            var noSignal = 0;
            var done     = 0;

            // Bounded concurrency to stay polite to Yahoo Finance and avoid 429s.
            var semaphore = new SemaphoreSlim(6);

            var tasks = universe.Select(async ticker =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    var outcome = await EvaluateTickerAsync(ticker, ct);

                    switch (outcome.Outcome)
                    {
                        case TickerScanOutcome.FetchFailed:
                            Interlocked.Increment(ref failed);
                            break;

                        case TickerScanOutcome.NoSignal:
                            // Normal, expected case — data was fine, the stock just
                            // isn't breaking out today. Not a failure.
                            Interlocked.Increment(ref noSignal);
                            break;

                        case TickerScanOutcome.Candidate:
                            var candidate = outcome.Candidate!;
                            if (candidate.SignalScore >= minSignalScore)
                            {
                                if (candidate.Direction == BreakoutDirection.BullishBreakout)
                                    bullish.Add(candidate);
                                else
                                    bearish.Add(candidate);
                            }
                            else
                            {
                                // Triggered a breakout but didn't clear the strength
                                // threshold — still a "signal", not a fetch failure.
                                Interlocked.Increment(ref noSignal);
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Breakout scan failed for {Ticker}", ticker);
                    Interlocked.Increment(ref failed);
                }
                finally
                {
                    semaphore.Release();
                    var d = Interlocked.Increment(ref done);
                    progress?.Report((d, universe.Count));
                }
            });

            await Task.WhenAll(tasks);

            var result = new BreakoutScanResult
            {
                BullishBreakouts   = bullish.OrderByDescending(b => b.SignalScore).ToList(),
                BearishBreakdowns  = bearish.OrderByDescending(b => b.SignalScore).ToList(),
                StocksScanned      = universe.Count,
                StocksWithNoSignal = noSignal,
                StocksFailed       = failed,
                ScannedAt          = DateTime.UtcNow,
                Duration           = sw.Elapsed
            };

            _logger.LogInformation(
                "Breakout scan complete: {Scanned} scanned, {NoSignal} quiet, {Failed} genuinely failed, " +
                "{Bull} bullish breakouts, {Bear} bearish breakdowns in {Ms}ms",
                result.StocksScanned, result.StocksWithNoSignal, result.StocksFailed,
                result.BullishBreakouts.Count, result.BearishBreakdowns.Count,
                sw.ElapsedMilliseconds);

            return result;
        }


        public async Task<TickerScanResult> EvaluateTickerAsync(string ticker, CancellationToken ct = default)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{", "").Replace("}", "");

            var stockTask = _dataService.GetStockAsync(ticker, ct);
            var techTask  = _dataService.GetTechnicalsAsync(ticker, ct);
            await Task.WhenAll(stockTask, techTask);

            var stock = await stockTask;
            var tech  = await techTask;

            // Genuine failure: we have no usable price/technical data for this ticker at all.
            if (stock == null || tech == null || stock.CurrentPrice <= 0)
                return new TickerScanResult { Outcome = TickerScanOutcome.FetchFailed };

            decimal price       = tech.LastClose > 0 ? tech.LastClose : stock.CurrentPrice;
            decimal volumeRatio = tech.AverageVolume20d > 0
                ? (tech.LastVolume / 10_000_000m) / tech.AverageVolume20d
                : 0m;

            // ── Breakout/breakdown trigger ────────────────────────────────────
            // Resistance/Support already carry a small buffer baked in upstream
            // (Resistance = 20-day high × 1.02, Support = 20-day low × 0.98), so
            // a simple strict ">"/"<" against them requires clearing a *fresh*
            // 20-day extreme by a further 2% — a genuinely rare event most days.
            // Test directly against price beyond the level with no extra
            // multiplier here; the 2% buffer upstream already does the "real
            // breakout, not just a new high" filtering job.
            bool brokeResistance = tech.Resistance > 0 && price >= tech.Resistance;
            bool brokeSupport    = tech.Support    > 0 && price <= tech.Support;

            if (!brokeResistance && !brokeSupport)
                // Data was fetched fine — this stock simply isn't breaking out
                // today. This is the expected, common outcome for most stocks
                // on most days, not a failure.
                return new TickerScanResult { Outcome = TickerScanOutcome.NoSignal };

            // They are mutually exclusive by construction since Support < Resistance.
            var direction    = brokeResistance ? BreakoutDirection.BullishBreakout : BreakoutDirection.BearishBreakdown;
            var triggerLevel = brokeResistance ? tech.Resistance : tech.Support;
            var breakoutPct  = triggerLevel > 0 ? Math.Abs(price - triggerLevel) / triggerLevel * 100m : 0m;

            var evidence = new List<string>();
            int score = 40; // base: a raw price breach alone is weak without confirmation
            bool macdConfirms;
            bool trendConfirms;
            decimal stopLoss;
            decimal target;

            if (direction == BreakoutDirection.BullishBreakout)
            {
                evidence.Add($"Price ₹{price:N2} closed above resistance ₹{triggerLevel:N2} (+{breakoutPct:F1}%)");

                bool volConfirms = volumeRatio >= 1.3m;
                if (volConfirms) { score += 20; evidence.Add($"Volume {volumeRatio:F1}x the 20-day average — confirms conviction"); }
                else               evidence.Add($"Volume only {volumeRatio:F1}x average — breakout lacks strong volume confirmation ⚠");

                macdConfirms = tech.MacdBullish;
                if (macdConfirms) { score += 15; evidence.Add("MACD bullish — momentum agrees with the breakout"); }
                else               evidence.Add("MACD not bullish yet — momentum hasn't fully confirmed ⚠");

                trendConfirms = tech.AboveSma50 && tech.AboveSma200;
                if (trendConfirms) { score += 15; evidence.Add("Price above both SMA50 and SMA200 — broader uptrend intact"); }
                else if (tech.AboveSma50) { score += 7; evidence.Add("Price above SMA50 but below SMA200 — uptrend not fully established"); }
                else evidence.Add("Price below SMA50/SMA200 — breakout runs against the broader trend ⚠");

                if (tech.Rsi is > 50 and < 75) { score += 10; evidence.Add($"RSI {tech.Rsi:F0} — healthy bullish momentum, not yet overbought"); }
                else if (tech.Rsi >= 75) { evidence.Add($"RSI {tech.Rsi:F0} — overbought, raises risk of a pullback ⚠"); }
                else { evidence.Add($"RSI {tech.Rsi:F0} — momentum hasn't caught up to the price move yet"); }

                bool near52WHigh = tech.High52Week > 0 && price >= tech.High52Week * 0.97m;
                if (near52WHigh) { score += 10; evidence.Add("Trading within 3% of its 52-week high — fresh strength, not a stale bounce"); }

                stopLoss = Math.Round(triggerLevel * 0.97m, 2);            // just below the breakout level
                target   = Math.Round(price + (price - tech.Support), 2); // simple measured move off the prior range
            }
            else
            {
                evidence.Add($"Price ₹{price:N2} closed below support ₹{triggerLevel:N2} (-{breakoutPct:F1}%)");

                bool volConfirms = volumeRatio >= 1.3m;
                if (volConfirms) { score += 20; evidence.Add($"Volume {volumeRatio:F1}x the 20-day average — confirms selling pressure"); }
                else               evidence.Add($"Volume only {volumeRatio:F1}x average — breakdown lacks strong volume confirmation ⚠");

                macdConfirms = !tech.MacdBullish;
                if (macdConfirms) { score += 15; evidence.Add("MACD bearish — momentum agrees with the breakdown"); }
                else               evidence.Add("MACD still bullish — momentum hasn't confirmed the breakdown yet ⚠");

                trendConfirms = !tech.AboveSma50 && !tech.AboveSma200;
                if (trendConfirms) { score += 15; evidence.Add("Price below both SMA50 and SMA200 — broader downtrend intact"); }
                else if (!tech.AboveSma50) { score += 7; evidence.Add("Price below SMA50 but above SMA200 — downtrend not fully established"); }
                else evidence.Add("Price above SMA50/SMA200 — breakdown runs against the broader trend ⚠");

                if (tech.Rsi is < 50 and > 25) { score += 10; evidence.Add($"RSI {tech.Rsi:F0} — confirms bearish momentum, not yet oversold"); }
                else if (tech.Rsi <= 25) { evidence.Add($"RSI {tech.Rsi:F0} — oversold, raises risk of a bounce ⚠"); }
                else { evidence.Add($"RSI {tech.Rsi:F0} — momentum hasn't caught up to the price move yet"); }

                bool near52WLow = tech.Low52Week > 0 && price <= tech.Low52Week * 1.03m;
                if (near52WLow) { score += 10; evidence.Add("Trading within 3% of its 52-week low — fresh weakness, not a temporary dip"); }

                stopLoss = Math.Round(triggerLevel * 1.03m, 2);               // just above the breakdown level (covers a short, or protects an exit)
                target   = Math.Max(Math.Round(price - (tech.Resistance - price), 2), 0); // simple measured move off the prior range
            }

            var candidate = new BreakoutCandidate
            {
                Ticker            = ticker,
                Name              = stock.Name,
                Sector            = stock.Sector.ToString(),
                Direction         = direction,
                CurrentPrice      = price,
                DayChangePercent  = tech.DayChangePercent,
                TriggerLevel      = triggerLevel,
                BreakoutPercent   = Math.Round(breakoutPct, 2),
                VolumeRatio       = Math.Round(volumeRatio, 2),
                SignalScore       = Math.Min(100, score),
                Rsi               = tech.Rsi,
                MacdConfirms      = macdConfirms,
                TrendConfirms     = trendConfirms,
                Evidence          = evidence,
                SuggestedStopLoss = stopLoss,
                SuggestedTarget   = target,
                ScannedAt         = DateTime.UtcNow
            };

            return new TickerScanResult { Outcome = TickerScanOutcome.Candidate, Candidate = candidate };
        }
    }
}
