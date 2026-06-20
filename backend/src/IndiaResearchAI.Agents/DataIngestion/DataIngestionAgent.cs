using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.DataIngestion
{
    /// <summary>
    /// Agent 1 — Data Ingestion Agent
    /// Pulls live prices, financials, technicals and news from Yahoo Finance.
    /// Tags every data point with timestamp and source.
    /// </summary>
    public class DataIngestionAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.DataIngestion;
        public override string    DisplayName => "Data Ingestion Agent";

        public DataIngestionAgent(
            IDataIngestionService      ds,
            IAzureFoundryService       fs,
            ILogger<DataIngestionAgent> l)
            : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var bullets  = new List<string>();
            var manifest = new Dictionary<string, object>
            {
                ["ticker"]     = ticker,
                ["fetched_at"] = DateTime.UtcNow.ToString("o"),
                ["sources"]    = new List<string>()
            };

            var sources = (List<string>)manifest["sources"];
            int score   = 0;

            // Fetch all sources in parallel
            var stockTask      = DataService.GetStockAsync(ticker, ct);
            var financialsTask = DataService.GetFinancialsAsync(ticker, ct);
            var techTask       = DataService.GetTechnicalsAsync(ticker, ct);
            var newsTask       = DataService.GetNewsAsync(ticker, 30, ct);

            await Task.WhenAll(stockTask, financialsTask, techTask, newsTask);

            var stock      = await stockTask;
            var financials = await financialsTask;
            var tech       = await techTask;
            var news       = await newsTask;

            // Price
            if (stock != null && stock.CurrentPrice > 0)
            {
                score += 30;
                sources.Add(stock.PriceSource);
                bullets.Add($"✓ Price: ₹{stock.CurrentPrice:N2} as of {stock.LastUpdated:dd-MMM-yyyy HH:mm} UTC · {stock.PriceSource}");
                manifest["price"]      = stock.CurrentPrice;
                manifest["price_time"] = stock.LastUpdated;
                manifest["exchange"]   = stock.Exchange.ToString();
            }
            else
            {
                bullets.Add("✗ Price unavailable — ticker may not be listed on NSE/BSE");
            }

            // Financials
            if (financials != null && (financials.Revenue > 0 || financials.Pe > 0))
            {
                score += 30;
                sources.Add("Yahoo Finance quoteSummary / chart meta");
                bullets.Add($"✓ Financials: Revenue ₹{financials.Revenue:N0} Cr · P/E {financials.Pe:F1}x · Quarter {financials.Quarter}");
                manifest["financials_quarter"] = financials.Quarter;
            }
            else
            {
                bullets.Add("⚠ Financial statements unavailable from Yahoo Finance");
            }

            // Technicals
            if (tech != null)
            {
                score += 20;
                sources.Add("Yahoo Finance OHLCV (computed RSI/MACD/SMA)");
                bullets.Add($"✓ Technicals: RSI {tech.Rsi:F0} · SMA50 ₹{tech.Sma50:N0} · SMA200 ₹{tech.Sma200:N0}");
                manifest["technicals_asof"] = tech.AsOf;
            }
            else
            {
                bullets.Add("⚠ Technical data unavailable — insufficient price history");
            }

            // News
            if (news.Any())
            {
                score += 20;
                sources.Add($"Yahoo Finance news ({news.Count} articles)");
                bullets.Add($"✓ News: {news.Count} articles · Latest: {news.Max(n => n.PublishedAt):dd-MMM-yyyy}");
                manifest["news_count"] = news.Count;
            }
            else
            {
                bullets.Add("⚠ No news articles found for this ticker");
            }

            manifest["data_quality_score"] = score;

            var summary = score >= 80
                ? $"All data sources successfully ingested for {ticker} from Yahoo Finance. Pipeline can proceed with full analysis."
                : score >= 40
                ? $"Partial data ingested for {ticker}. Some sources unavailable — analysis quality may be reduced."
                : $"Critical data ingestion failure for {ticker}. Verify ticker exists on NSE (suffix .NS) or BSE (suffix .BO).";

            return new AgentResult
            {
                Score   = Clamp(score),
                Summary = summary,
                Bullets = bullets,
                Details = manifest
            };
        }
    }
}
