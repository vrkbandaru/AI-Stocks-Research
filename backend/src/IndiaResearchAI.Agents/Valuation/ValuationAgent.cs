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

            // DCF discount/premium — finer-grained bands than before.
            // A simple Gordon-growth DCF systematically undervalues quality growth
            // compounders (common for IT/Infra), so small premiums (0% to -15%)
            // are treated as a mild, not severe, negative.
            if      (discountToDcf > 25m)  score += 22;
            else if (discountToDcf > 15m)  score += 15;
            else if (discountToDcf > 5m)   score += 9;
            else if (discountToDcf > -5m)  score += 3;   // roughly fairly valued
            else if (discountToDcf > -15m) score -= 4;   // modest premium — common, not alarming
            else if (discountToDcf > -30m) score -= 10;
            else                            score -= 16;

            // P/E — smoother gradient instead of a flat zero-bonus 25-40x band,
            // which previously made most quality large-caps score exactly 50 here.
            if      (f.Pe <= 0)            score += 0;   // unavailable, no signal either way
            else if (f.Pe < 15m)            score += 14;
            else if (f.Pe < 22m)            score += 9;
            else if (f.Pe < 30m)            score += 4;
            else if (f.Pe < 40m)            score -= 2;
            else if (f.Pe < 60m)            score -= 9;
            else                             score -= 15;

            return Clamp(score);
        }
    }
}
