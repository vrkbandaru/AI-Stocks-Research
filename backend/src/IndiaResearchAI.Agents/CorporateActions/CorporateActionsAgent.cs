using System.Text.Json;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.CorporateActions
{
    /// <summary>
    /// Agent 9: Corporate Actions Agent
    /// Tracks dividends, splits, bonuses and buy-backs via Yahoo Finance events API.
    /// </summary>
    public class CorporateActionsAgent : BaseAgent
    {
        private readonly IHttpClientFactory _httpFactory;

        public override AgentType AgentType   => AgentType.CorporateActions;
        public override string    DisplayName => "Corporate Actions Agent";

        public CorporateActionsAgent(
            IDataIngestionService       ds,
            IAzureFoundryService        fs,
            IHttpClientFactory          httpFactory,
            ILogger<CorporateActionsAgent> l)
            : base(ds, fs, l)
        {
            _httpFactory = httpFactory;
        }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            // Sanitise ticker — remove any stray characters
            ticker = ticker.Trim().ToUpperInvariant()
                           .Replace("{", "").Replace("}", "");

            var bullets = new List<string>();
            var actions = new List<string>();
            int score   = 65; // neutral default

            try
            {
                // Use string interpolation — no string.Format with {0} templates.
                // Percent-encode the path segment: tickers like M&M or BAJAJ-AUTO
                // contain characters that break an unescaped URL path.
                var symbol = $"{ticker}.NS";
                var url    = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(symbol)}" +
                             "?interval=1d&range=1y&events=div%2Csplit%2Cearn";

                var client = _httpFactory.CreateClient("YahooFinance");
                var resp   = await client.GetAsync(url, ct);

                // Try BSE if NSE fails
                if (!resp.IsSuccessStatusCode)
                {
                    var bseSymbol = $"{ticker}.BO";
                    url  = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(bseSymbol)}" +
                           "?interval=1d&range=1y&events=div%2Csplit%2Cearn";
                    resp = await client.GetAsync(url, ct);
                }

                if (!resp.IsSuccessStatusCode)
                {
                    Logger.LogWarning("Corporate actions fetch {Status} for {Ticker}", resp.StatusCode, ticker);
                    return FallbackResult(ticker);
                }

                var json  = await resp.Content.ReadAsStringAsync(ct);
                var doc   = JsonDocument.Parse(json);
                var chart = doc.RootElement.GetProperty("chart").GetProperty("result");

                if (chart.ValueKind == JsonValueKind.Null || chart.GetArrayLength() == 0)
                    return FallbackResult(ticker);

                var chartData = chart[0];

                // ── Dividends ─────────────────────────────────────────────────
                if (chartData.TryGetProperty("events", out var events))
                {
                    if (events.TryGetProperty("dividends", out var divs))
                    {
                        var divList = divs.EnumerateObject()
                            .Select(d =>
                            {
                                decimal amount = 0;
                                DateTime date  = DateTime.UtcNow;
                                if (d.Value.TryGetProperty("amount", out var a))
                                    amount = a.GetDecimal();
                                if (d.Value.TryGetProperty("date", out var dt))
                                    date = DateTimeOffset.FromUnixTimeSeconds(dt.GetInt64()).UtcDateTime;
                                return new { Amount = amount, Date = date };
                            })
                            .OrderByDescending(x => x.Date)
                            .Take(3)
                            .ToList();

                        if (divList.Any())
                        {
                            score += 10; // positive: company returns capital
                            foreach (var d in divList)
                            {
                                var line = $"Dividend ₹{d.Amount:F2} declared on {d.Date:dd-MMM-yyyy}";
                                bullets.Add($"💰 {line}");
                                actions.Add(line);
                            }
                        }
                        else
                        {
                            bullets.Add("No dividends declared in last 12 months");
                        }
                    }

                    // ── Stock Splits ──────────────────────────────────────────
                    if (events.TryGetProperty("splits", out var splits))
                    {
                        foreach (var s in splits.EnumerateObject().Take(3))
                        {
                            DateTime date = DateTime.UtcNow;
                            string   ratio = "N/A";
                            if (s.Value.TryGetProperty("date", out var dt))
                                date = DateTimeOffset.FromUnixTimeSeconds(dt.GetInt64()).UtcDateTime;
                            if (s.Value.TryGetProperty("splitRatio", out var r))
                                ratio = r.GetString() ?? "N/A";

                            var line = $"Stock split {ratio} on {date:dd-MMM-yyyy}";
                            bullets.Add($"✂ {line}");
                            actions.Add(line);
                        }
                    }

                    // ── Earnings dates ────────────────────────────────────────
                    if (events.TryGetProperty("earnings", out var earnings))
                    {
                        var nextEarnings = earnings.EnumerateObject()
                            .Select(e =>
                            {
                                DateTime date = DateTime.UtcNow;
                                if (e.Value.TryGetProperty("date", out var dt))
                                    date = DateTimeOffset.FromUnixTimeSeconds(dt.GetInt64()).UtcDateTime;
                                return date;
                            })
                            .Where(d => d > DateTime.UtcNow)
                            .OrderBy(d => d)
                            .FirstOrDefault();

                        if (nextEarnings != default)
                        {
                            var daysTo = (int)(nextEarnings - DateTime.UtcNow).TotalDays;
                            bullets.Add($"📅 Next earnings: {nextEarnings:dd-MMM-yyyy} ({daysTo} days)");
                        }
                    }
                }

                if (!bullets.Any())
                    bullets.Add("No significant corporate actions recorded in last 12 months");

                // ── AI summary of implications ─────────────────────────────────
                var context = new Dictionary<string, object>
                {
                    ["ticker"]         = ticker,
                    ["actions"]        = actions,
                    ["dividend_count"] = actions.Count(a => a.Contains("Dividend"))
                };

                var summary = await FoundryService.AnalyzeWithContextAsync(
                    $"In 2 sentences, comment on the capital return policy and corporate actions " +
                    $"signal quality for {ticker}. Highlight any investor-relevant implications.",
                    context, ct);

                return new AgentResult
                {
                    Score   = Clamp(score),
                    Summary = summary,
                    Bullets = bullets,
                    Details = new Dictionary<string, object>
                    {
                        ["actions"] = actions,
                        ["count"]   = actions.Count
                    }
                };
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "CorporateActions failed for {Ticker}", ticker);
                return FallbackResult(ticker);
            }
        }

        private static AgentResult FallbackResult(string ticker) => new()
        {
            Score   = 60,
            Summary = $"Corporate actions data could not be retrieved for {ticker}. " +
                       "Analysis proceeds without this input.",
            Bullets = new List<string>
            {
                "Corporate actions unavailable — check NSE/BSE filings directly",
                "No dividend or split data retrieved from Yahoo Finance"
            }
        };
    }
}
