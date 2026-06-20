using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Technical
{
    public class TechnicalAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.Technical;
        public override string    DisplayName => "Technical Agent";

        public TechnicalAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<TechnicalAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var tech = await DataService.GetTechnicalsAsync(ticker, ct);
            if (tech == null)
                return new AgentResult
                {
                    Score   = 45,
                    Summary = $"Technical data unavailable for {ticker} — insufficient price history on Yahoo Finance.",
                    Bullets = new List<string>
                    {
                        "Technical indicators require at least 14 days of price history",
                        "Try again after the stock has more trading history",
                        "Analysis will proceed with reduced technical weighting"
                    }
                };

            int score = ComputeScore(tech);

            var context = new Dictionary<string, object>
            {
                ["ticker"]       = ticker,
                ["rsi"]          = tech.Rsi,
                ["macd_bullish"] = tech.MacdBullish,
                ["above_sma50"]  = tech.AboveSma50,
                ["above_sma200"] = tech.AboveSma200,
                ["support"]      = tech.Support,
                ["resistance"]   = tech.Resistance,
                ["sma50"]        = tech.Sma50,
                ["sma200"]       = tech.Sma200
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"Provide a 2-sentence technical analysis summary for {ticker} " +
                "covering trend direction, momentum and key price levels. Be specific.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = new List<string>
                {
                    $"RSI {tech.Rsi:F0} — {(tech.Rsi > 70 ? "overbought ⚠" : tech.Rsi < 30 ? "oversold ✓" : "neutral range ✓")}",
                    $"MACD {(tech.MacdBullish ? "bullish crossover ✓" : "bearish / no signal ✗")}",
                    $"Price vs SMA50: {(tech.AboveSma50 ? "Above ✓" : "Below ✗")} (₹{tech.Sma50:N0}) | " +
                    $"SMA200: {(tech.AboveSma200 ? "Above ✓" : "Below ✗")} (₹{tech.Sma200:N0})",
                    $"Support ₹{tech.Support:N0} | Resistance ₹{tech.Resistance:N0} | " +
                    $"Avg Vol {tech.AverageVolume20d:F1} Cr/day"
                },
                Details = context
            };
        }

        private static int ComputeScore(TechnicalData t)
        {
            int score = 40;
            if (t.AboveSma200) score += 20;
            if (t.AboveSma50)  score += 10;
            if (t.MacdBullish) score += 12;
            if (t.Rsi is > 40 and < 70) score += 10;
            else if (t.Rsi > 70) score -= 8;
            else if (t.Rsi < 30) score += 5;
            return Clamp(score);
        }
    }
}

namespace IndiaResearchAI.Agents.NewsSentiment
{
    public class NewsSentimentAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.NewsSentiment;
        public override string    DisplayName => "News & Sentiment Agent";

        public NewsSentimentAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<NewsSentimentAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var news = await DataService.GetNewsAsync(ticker, 30, ct);

            if (!news.Any())
                return new AgentResult
                {
                    Score   = 50,
                    Summary = $"No recent news found for {ticker} on Yahoo Finance. Sentiment defaults to neutral.",
                    Bullets = new List<string> { "No news articles in the last 30 days", "Sentiment scored as neutral (50)" }
                };

            int positive = news.Count(n => n.Sentiment == SentimentLabel.Positive);
            int negative = news.Count(n => n.Sentiment == SentimentLabel.Negative);
            double avgScore = (double)news.Average(n => n.SentimentScore);
            int score = Clamp(50 + (int)(avgScore * 40));

            var context = new Dictionary<string, object>
            {
                ["ticker"]           = ticker,
                ["total_articles"]   = news.Count,
                ["positive_count"]   = positive,
                ["negative_count"]   = negative,
                ["avg_sentiment"]    = Math.Round(avgScore, 2),
                ["top_headlines"]    = news.Take(3).Select(n => n.Headline).ToList()
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"Summarise the news and market sentiment for {ticker} in 2 sentences. " +
                "Highlight any major catalysts or risk events from the headlines.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = new List<string>
                {
                    $"{news.Count} articles analysed · Positive: {positive} · Negative: {negative} · Avg score: {avgScore:F2}",
                    news.Count > 0 ? $"Latest: {news.Max(n => n.PublishedAt):dd-MMM-yyyy}" : "No dated articles",
                    news.FirstOrDefault()?.Headline ?? "No headline available",
                    $"Source: {news.FirstOrDefault()?.Source ?? "Yahoo Finance"}"
                },
                Details = context
            };
        }
    }
}

namespace IndiaResearchAI.Agents.Risk
{
    public class RiskAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.Risk;
        public override string    DisplayName => "Risk Agent";

        public RiskAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<RiskAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var stock = await DataService.GetStockAsync(ticker, ct);
            var fin   = await DataService.GetFinancialsAsync(ticker, ct);

            if (stock == null)
                return new AgentResult
                {
                    Score   = 80,
                    Summary = $"Stock data unavailable for {ticker} — risk cannot be fully assessed.",
                    Bullets = new List<string> { "Stock not found — risk defaults to elevated (80/100)" }
                };

            int liquidityRisk = stock.AverageDailyVolume < 5   ? 35 :
                                stock.AverageDailyVolume < 20  ? 20 :
                                stock.AverageDailyVolume < 100 ? 10 : 0;

            int leverageRisk  = fin == null ? 15 :
                                fin.DebtToEquity > 2.0m ? 30 :
                                fin.DebtToEquity > 1.0m ? 18 :
                                fin.DebtToEquity > 0.5m ? 8  : 0;

            int marketCapRisk = stock.MarketCap < 500   ? 15 :  // Small cap
                                stock.MarketCap < 5000  ? 8  :  // Mid cap
                                0;                               // Large cap

            int riskScore = Clamp(20 + liquidityRisk + leverageRisk + marketCapRisk);

            var context = new Dictionary<string, object>
            {
                ["ticker"]              = ticker,
                ["debt_to_equity"]      = fin?.DebtToEquity ?? 0m,
                ["avg_daily_vol_cr"]    = stock.AverageDailyVolume,
                ["market_cap_cr"]       = stock.MarketCap,
                ["liquidity_risk_pts"]  = liquidityRisk,
                ["leverage_risk_pts"]   = leverageRisk,
                ["market_cap_risk_pts"] = marketCapRisk,
                ["composite_risk"]      = riskScore
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"Provide a 2-sentence risk assessment for {ticker} covering " +
                "leverage, liquidity, market cap risk and key downside scenarios.",
                context, ct);

            string capLabel = stock.MarketCap > 20000 ? "Large cap" :
                              stock.MarketCap > 5000  ? "Mid cap"   : "Small cap";

            return new AgentResult
            {
                Score   = riskScore,
                Summary = summary,
                Bullets = new List<string>
                {
                    $"Leverage: D/E {fin?.DebtToEquity:F2} — " +
                    $"{(fin?.DebtToEquity < 0.3m ? "conservative ✓" : fin?.DebtToEquity < 1.0m ? "moderate" : "elevated ⚠")}",
                    $"Liquidity: ₹{stock.AverageDailyVolume:F1} Cr avg daily volume — " +
                    $"{(stock.AverageDailyVolume > 100 ? "high liquidity ✓" : stock.AverageDailyVolume > 20 ? "adequate" : "low ⚠ — exit risk")}",
                    $"{capLabel} · Market cap ₹{stock.MarketCap:N0} Cr",
                    $"Composite risk score: {riskScore}/100 (lower = safer)"
                },
                Details = context
            };
        }
    }
}

namespace IndiaResearchAI.Agents.MacroSector
{
    public class MacroSectorAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.MacroSector;
        public override string    DisplayName => "Macro / Sector Agent";

        public MacroSectorAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<MacroSectorAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var stock = await DataService.GetStockAsync(ticker, ct);
            if (stock == null)
                return new AgentResult
                {
                    Score   = 60,
                    Summary = $"Stock data unavailable for {ticker} — macro analysis uses generic India context.",
                    Bullets = new List<string> { "Macro analysis requires stock sector data", "Generic India GDP growth ~6.8% applied" }
                };

            var macroMap = new Dictionary<Sector, (int Score, string Narrative)>
            {
                [Sector.Defense]        = (92, "India defence budget 3yr CAGR 13%. Make-in-India mandate accelerating. Export pipeline growing to SEA and Middle East."),
                [Sector.Renewable]      = (94, "India 500 GW solar target by 2030. PM Surya Ghar scheme adds ~10 GW/yr addressable demand. Multi-decade policy tailwind."),
                [Sector.Infrastructure] = (84, "National Infrastructure Pipeline ₹111L Cr. Rail, roads, ports all expanding. Strong order visibility through FY28."),
                [Sector.Technology]     = (80, "PLI scheme driving electronics manufacturing. India IT sector resilient. Export competitiveness improving."),
                [Sector.Telecom]        = (67, "5G rollout driving equipment demand. Defence telecom niche has strong policy support."),
                [Sector.Banking]        = (74, "Credit growth 15% YoY. NPA cycle at decadal lows. RBI policy supportive of growth."),
                [Sector.FMCG]           = (68, "Rural recovery ongoing. Premiumisation trend intact. Volume growth modest 4-6% YoY."),
                [Sector.Auto]           = (72, "EV transition underway. PV and CV cycle positive. PLI for auto components a tailwind."),
                [Sector.Healthcare]     = (76, "CDSCO approvals accelerating. Export pharma resilient. US generic competition normalising."),
                [Sector.Energy]         = (70, "India energy demand growing 5-6%/yr. Coal transition slow but renewables accelerating."),
                [Sector.Aerospace]      = (88, "HAL, DRDO and private aerospace ecosystem developing. ISRO commercialisation a catalyst."),
                [Sector.Other]          = (62, "Sector-specific macro context not mapped. India GDP growth ~6.8% provides base tailwind.")
            };

            var (score, narrative) = macroMap.TryGetValue(stock.Sector, out var v) ? v : (62, "India GDP ~6.8%. Sector-specific analysis pending.");

            var context = new Dictionary<string, object>
            {
                ["ticker"]         = ticker,
                ["sector"]         = stock.Sector.ToString(),
                ["macro_score"]    = score,
                ["india_gdp"]      = 6.8,
                ["policy_stance"]  = score > 80 ? "Strongly supportive" : score > 65 ? "Neutral-positive" : "Mixed"
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"In 2 sentences, describe the India macro and sector tailwinds/headwinds " +
                $"for {ticker} operating in the {stock.Sector} sector. Be specific to India.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = new List<string>
                {
                    narrative,
                    $"Sector: {stock.Sector} | India GDP ~6.8% | Policy: {context["policy_stance"]}",
                    $"Macro score: {score}/100"
                },
                Details = context
            };
        }
    }
}
