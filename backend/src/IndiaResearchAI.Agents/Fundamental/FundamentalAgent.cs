using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Fundamental
{
    public class FundamentalAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.Fundamental;
        public override string    DisplayName => "Fundamental Agent";

        public FundamentalAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<FundamentalAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var fin = await DataService.GetFinancialsAsync(ticker, ct);

            if (fin == null)
                return new AgentResult
                {
                    Score   = 40,
                    Summary = $"Financial data unavailable for {ticker} from Yahoo Finance. " +
                               "Fundamental scoring defaults to 40.",
                    Bullets = new List<string>
                    {
                        "Financial statements not available — try a different ticker",
                        "Ensure the stock is listed on NSE or BSE with sufficient trading history"
                    }
                };

            int score = ComputeScore(fin);

            var context = new Dictionary<string, object>
            {
                ["ticker"]             = ticker,
                ["revenue_cr"]         = fin.Revenue,
                ["revenue_growth_pct"] = fin.RevenueGrowthYoY,
                ["ebitda_margin_pct"]  = fin.EbitdaMargin,
                ["net_margin_pct"]     = fin.NetMargin,
                ["roe_pct"]            = fin.Roe,
                ["roce_pct"]           = fin.Roce,
                ["debt_to_equity"]     = fin.DebtToEquity,
                ["free_cash_flow_cr"]  = fin.FreeCashFlow,
                ["order_book_cr"]      = fin.OrderBook,
                ["quarter"]            = fin.Quarter
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"Provide a 2-sentence fundamental analysis summary for {ticker} " +
                "focusing on business quality, growth trajectory and capital efficiency. " +
                "Be specific and data-driven.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = BuildBullets(fin),
                Details = context
            };
        }

        private static int ComputeScore(FinancialData f)
        {
            int score = 50;

            // Revenue growth — closed the 0-8% gap that previously left mature,
            // steady-growth companies (typical for large IT/Infra names) untouched at 50.
            if      (f.RevenueGrowthYoY > 25)  score += 15;
            else if (f.RevenueGrowthYoY > 15)  score += 10;
            else if (f.RevenueGrowthYoY > 8)   score += 6;
            else if (f.RevenueGrowthYoY > 3)   score += 2;   // steady, modest growth
            else if (f.RevenueGrowthYoY >= 0)  score -= 3;   // flat — mildly negative signal
            else                                score -= 15;

            // EBITDA margin — closed the 8-15% gap.
            if      (f.EbitdaMargin > 22) score += 10;
            else if (f.EbitdaMargin > 15) score += 6;
            else if (f.EbitdaMargin > 8)  score += 1;        // decent, unremarkable margin
            else if (f.EbitdaMargin > 0)  score -= 10;

            // ROCE — closed the 10-15% gap.
            if      (f.Roce > 25) score += 10;
            else if (f.Roce > 15) score += 6;
            else if (f.Roce > 10) score += 1;                // acceptable capital efficiency
            else if (f.Roce > 0)  score -= 10;

            // Debt
            if      (f.DebtToEquity < 0.3m) score += 8;
            else if (f.DebtToEquity > 1.5m) score -= 12;
            else if (f.DebtToEquity > 0.8m) score -= 4;      // moderate leverage, mild drag

            // Order book (defense/infra stocks)
            if (f.OrderBook > 0 && f.Revenue > 0 && f.OrderBook / f.Revenue > 4)
                score += 7;

            return Clamp(score);
        }

        private static List<string> BuildBullets(FinancialData f)
        {
            var bullets = new List<string>
            {
                f.Revenue > 0
                    ? $"Revenue ₹{f.Revenue:N0} Cr | Growth {f.RevenueGrowthYoY:F1}% YoY | Quarter: {f.Quarter}"
                    : $"Revenue data unavailable | Quarter: {f.Quarter}",
                f.EbitdaMargin > 0
                    ? $"EBITDA margin {f.EbitdaMargin:F1}% | Net margin {f.NetMargin:F1}%"
                    : "Margin data unavailable",
                f.Roce > 0
                    ? $"ROCE {f.Roce:F1}% | ROE {f.Roe:F1}%"
                    : "Return ratios unavailable",
                f.DebtToEquity >= 0
                    ? $"D/E {f.DebtToEquity:F2} — {(f.DebtToEquity == 0 ? "debt-free ✓" : f.DebtToEquity < 0.5m ? "conservative leverage ✓" : f.DebtToEquity < 1.5m ? "moderate" : "elevated ⚠")}"
                    : "Debt data unavailable",
                f.FreeCashFlow != 0
                    ? $"Free cash flow ₹{f.FreeCashFlow:N0} Cr"
                    : "Free cash flow data unavailable"
            };

            if (f.OrderBook > 0)
                bullets.Add($"Order book ₹{f.OrderBook:N0} Cr ({f.OrderBook / Math.Max(f.Revenue, 1):F1}x revenue cover)");

            return bullets;
        }
    }
}
