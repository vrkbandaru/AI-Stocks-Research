using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.DataValidation
{
    /// <summary>
    /// Agent 2 — Data Validation Agent
    /// Validates quality of ingested data. Blocks pipeline on critical failures.
    /// </summary>
    public class DataValidationAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.DataValidation;
        public override string    DisplayName => "Data Validation Agent";

        public DataValidationAgent(
            IDataIngestionService       ds,
            IAzureFoundryService        fs,
            ILogger<DataValidationAgent> l)
            : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var bullets  = new List<string>();
            var warnings = new List<string>();
            var errors   = new List<string>();
            int score    = 100;

            // ── Stock / Price ─────────────────────────────────────────────────
            var stock = await DataService.GetStockAsync(ticker, ct);
            if (stock == null)
            {
                errors.Add($"'{ticker}' not found on NSE (.NS) or BSE (.BO)");
                score -= 50;
                bullets.Add($"✗ CRITICAL: {ticker} not found — cannot proceed");
            }
            else if (stock.CurrentPrice <= 0)
            {
                errors.Add("Price is zero — market may be closed or ticker invalid");
                score -= 30;
                bullets.Add($"✗ Invalid price ₹{stock.CurrentPrice} for {ticker}");
            }
            else if (stock.LastUpdated < DateTime.UtcNow.AddHours(-8))
            {
                warnings.Add("Price data older than 8 hours");
                score -= 10;
                bullets.Add($"⚠ Stale price: last updated {stock.LastUpdated:HH:mm} UTC");
            }
            else
            {
                bullets.Add($"✓ Price valid: ₹{stock.CurrentPrice:N2} · {stock.PriceSource}");
            }

            // ── Financials ────────────────────────────────────────────────────
            var fin = await DataService.GetFinancialsAsync(ticker, ct);
            if (fin == null)
            {
                warnings.Add("Financial statements unavailable");
                score -= 20;
                bullets.Add("⚠ No financials — fundamental scoring will use defaults");
            }
            else if (fin.Revenue <= 0 && fin.Pe <= 0)
            {
                warnings.Add("Both revenue and P/E are zero — data may be incomplete");
                score -= 10;
                bullets.Add($"⚠ Sparse financials: Revenue ₹{fin.Revenue:N0} Cr · P/E {fin.Pe:F1}x");
            }
            else
            {
                bullets.Add($"✓ Financials valid: Revenue ₹{fin.Revenue:N0} Cr · P/E {fin.Pe:F1}x · Quarter {fin.Quarter}");
            }

            // ── Technicals ────────────────────────────────────────────────────
            var tech = await DataService.GetTechnicalsAsync(ticker, ct);
            if (tech == null)
            {
                warnings.Add("Insufficient price history for technical indicators");
                score -= 15;
                bullets.Add("⚠ Technical data unavailable — less than 14 days price history");
            }
            else if (tech.Rsi is < 0 or > 100)
            {
                warnings.Add("RSI out of valid range");
                score -= 5;
                bullets.Add($"⚠ RSI value {tech.Rsi:F0} is out of valid range");
            }
            else
            {
                bullets.Add($"✓ Technicals valid: RSI {tech.Rsi:F0} · MACD {(tech.MacdBullish ? "Bullish" : "Bearish")} · {tech.AsOf:dd-MMM HH:mm} UTC");
            }

            // ── News ──────────────────────────────────────────────────────────
            var news = await DataService.GetNewsAsync(ticker, 30, ct);
            if (!news.Any())
            {
                warnings.Add("No recent news — sentiment will default to neutral");
                score -= 5;
                bullets.Add("⚠ No news articles found in last 30 days");
            }
            else
            {
                bullets.Add($"✓ News valid: {news.Count} articles · Latest: {news.Max(n => n.PublishedAt):dd-MMM-yyyy}");
            }

            score = Clamp(score);
            bool passed = errors.Count == 0 && score >= 40;

            var summary = passed
                ? $"Data validation passed for {ticker} — quality score {score}/100. " +
                  $"{warnings.Count} warning(s). Analysis can proceed."
                : $"Data validation failed for {ticker} — quality score {score}/100. " +
                  $"{errors.Count} critical error(s): {string.Join("; ", errors)}";

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = bullets,
                Details = new Dictionary<string, object>
                {
                    ["passed"]          = passed,
                    ["errors"]          = errors,
                    ["warnings"]        = warnings,
                    ["quality_score"]   = score
                }
            };
        }
    }
}
