using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Valuation
{
    public class ValuationAgent : BaseAgent
    {
        public override AgentType AgentType   => AgentType.Valuation;
        public override string    DisplayName => "Valuation Agent";

        public ValuationAgent(IDataIngestionService ds, IAzureFoundryService fs,
            ILogger<ValuationAgent> l) : base(ds, fs, l) { }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var stock = await DataService.GetStockAsync(ticker, ct);
            var fin   = await DataService.GetFinancialsAsync(ticker, ct);

            if (stock == null)
                return new AgentResult
                {
                    Score   = 50,
                    Summary = $"Stock data unavailable for {ticker}. Valuation cannot be computed.",
                    Bullets = new List<string> { "Price data required for valuation analysis" }
                };

            decimal currentPrice = stock.CurrentPrice;

            // If financials missing, use price-only valuation
            if (fin == null || (fin.Pe <= 0 && fin.DcfFairValue <= 0))
                return new AgentResult
                {
                    Score   = 50,
                    Summary = $"Insufficient financial data for {ticker}. " +
                               $"Current price ₹{currentPrice:N2}. P/E and DCF unavailable from Yahoo Finance.",
                    Bullets = new List<string>
                    {
                        $"Current price: ₹{currentPrice:N2}",
                        "P/E ratio unavailable — financials not returned by Yahoo Finance",
                        "DCF fair value cannot be computed without revenue/FCF data",
                        "Score defaults to 50 (neutral)"
                    }
                };

            decimal discountToDcf = 0m;
            if (fin.DcfFairValue > 0 && currentPrice > 0)
                discountToDcf = (fin.DcfFairValue - currentPrice) / fin.DcfFairValue * 100m;

            int score = ComputeScore(fin, discountToDcf);

            var context = new Dictionary<string, object>
            {
                ["ticker"]              = ticker,
                ["current_price_inr"]   = currentPrice,
                ["pe_ratio"]            = fin.Pe,
                ["pb_ratio"]            = fin.Pb,
                ["dcf_fair_value_inr"]  = fin.DcfFairValue,
                ["discount_to_dcf_pct"] = Math.Round(discountToDcf, 1),
                ["eps"]                 = fin.Eps,
                ["revenue_growth_pct"]  = fin.RevenueGrowthYoY
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"Provide a 2-sentence valuation assessment for {ticker}. " +
                "Comment on whether the current price offers adequate margin of safety vs intrinsic value. " +
                "Reference specific numbers.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = new List<string>
                {
                    fin.Pe > 0
                        ? $"P/E {fin.Pe:F1}x | P/B {fin.Pb:F1}x"
                        : "P/E and P/B unavailable",
                    fin.DcfFairValue > 0
                        ? $"DCF fair value ₹{fin.DcfFairValue:N0} vs current ₹{currentPrice:N0} " +
                          $"({(discountToDcf >= 0 ? "+" : "")}{discountToDcf:F1}% {(discountToDcf > 0 ? "discount ✓" : "premium ⚠")})"
                        : $"DCF fair value unavailable | Current price ₹{currentPrice:N0}",
                    fin.Eps > 0
                        ? $"EPS ₹{fin.Eps:F2} | Revenue growth {fin.RevenueGrowthYoY:F1}% YoY"
                        : $"EPS unavailable | Revenue growth {fin.RevenueGrowthYoY:F1}% YoY"
                },
                Details = context
            };
        }

        private static int ComputeScore(FinancialData f, decimal discountToDcf)
        {
            int score = 50;
            if      (discountToDcf > 20m)  score += 20;
            else if (discountToDcf > 10m)  score += 12;
            else if (discountToDcf > 0m)   score += 5;
            else if (discountToDcf < -20m) score -= 20;
            else if (discountToDcf < 0m)   score -= 8;

            if      (f.Pe > 0 && f.Pe < 15)  score += 12;
            else if (f.Pe > 0 && f.Pe < 25)  score += 6;
            else if (f.Pe > 0 && f.Pe < 40)  score += 0;
            else if (f.Pe > 40)               score -= 8;
            return Clamp(score);
        }
    }
}
