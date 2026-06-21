using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;

namespace IndiaResearchAI.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class DiagnosticsController : ControllerBase
    {
        private readonly IHttpClientFactory           _httpFactory;
        private readonly IAzureFoundryService         _foundry;
        private readonly IDataIngestionService        _ingestion;
        private readonly ILogger<DiagnosticsController> _logger;

        public DiagnosticsController(
            IHttpClientFactory            httpFactory,
            IAzureFoundryService          foundry,
            IDataIngestionService         ingestion,
            ILogger<DiagnosticsController> logger)
        {
            _httpFactory = httpFactory;
            _foundry     = foundry;
            _ingestion   = ingestion;
            _logger      = logger;
        }

        /// <summary>
        /// Full system health check — tests every external dependency.
        /// GET /api/diagnostics/health
        /// </summary>
        [HttpGet("health")]
        public async Task<IActionResult> FullHealth(CancellationToken ct)
        {
            var results = new Dictionary<string, object>();
            var allOk   = true;

            // 1. Yahoo Finance — price endpoint
            var yfPrice = await CheckYahooPrice("RELIANCE", ct);
            results["yahoo_finance_price"] = yfPrice;
            if (!yfPrice.Ok) allOk = false;

            // 2. Yahoo Finance — chart/technicals endpoint
            var yfChart = await CheckYahooChart("TCS", ct);
            results["yahoo_finance_chart"] = yfChart;
            if (!yfChart.Ok) allOk = false;

            // 3. Yahoo Finance — news endpoint
            var yfNews = await CheckYahooNews("INFY", ct);
            results["yahoo_finance_news"] = yfNews;
            if (!yfNews.Ok) allOk = false;

            // 4. Yahoo Finance — quoteSummary / crumb auth
            var yfSummary = await CheckYahooSummary("HAL", ct);
            results["yahoo_finance_fundamentals"] = yfSummary;
            // Non-critical: pipeline falls back gracefully

            // 5. Active AI model (Azure AI Foundry or Ollama — whichever is selected)
            var foundry = await CheckActiveAiModel(ct);
            results["ai_model"] = foundry;
            if (!foundry.Ok) allOk = false;

            // 6. Live ticker test — full stock fetch
            var liveTicker = await CheckLiveTicker("HAL", ct);
            results["live_ticker_hal"] = liveTicker;
            if (!liveTicker.Ok) allOk = false;

            var status = new
            {
                healthy    = allOk,
                timestamp  = DateTime.UtcNow,
                environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown",
                checks     = results
            };

            return allOk ? Ok(status) : StatusCode(503, status);
        }

        /// <summary>
        /// Quick ping — app is alive.
        /// GET /api/diagnostics/ping
        /// </summary>
        [HttpGet("ping")]
        public IActionResult Ping() =>
            Ok(new { status = "alive", timestamp = DateTime.UtcNow, version = "1.0.0" });

        /// <summary>
        /// Test a specific ticker fetch end-to-end.
        /// GET /api/diagnostics/ticker/{ticker}
        /// </summary>
        [HttpGet("ticker/{ticker}")]
        public async Task<IActionResult> TestTicker(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant();
            var sw = Stopwatch.StartNew();
            var result = new Dictionary<string, object?> { ["ticker"] = ticker };

            try
            {
                var stock = await _ingestion.GetStockAsync(ticker, ct);
                result["price_fetch"] = stock != null && stock.CurrentPrice > 0
                    ? new { ok = true,  price = stock.CurrentPrice, source = stock.PriceSource, name = stock.Name }
                    : new { ok = false, error = "Price is zero or stock not found" };

                var financials = await _ingestion.GetFinancialsAsync(ticker, ct);
                result["financials_fetch"] = financials != null
                    ? new { ok = true,  quarter = financials.Quarter, revenue = financials.Revenue, pe = financials.Pe }
                    : new { ok = false, error = "Financials unavailable" };

                var technicals = await _ingestion.GetTechnicalsAsync(ticker, ct);
                result["technicals_fetch"] = technicals != null
                    ? new { ok = true,  rsi = technicals.Rsi, sma50 = technicals.Sma50, macd_bullish = technicals.MacdBullish }
                    : new { ok = false, error = "Technical data unavailable (insufficient price history)" };

                var news = await _ingestion.GetNewsAsync(ticker, 30, ct);
                result["news_fetch"] = new { ok = true, count = news.Count, sample = news.FirstOrDefault()?.Headline };

                result["overall"] = stock?.CurrentPrice > 0 ? "PASS" : "FAIL";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
                result["overall"] = "ERROR";
            }

            result["elapsed_ms"] = sw.ElapsedMilliseconds;
            return Ok(result);
        }

        /// <summary>
        /// Test the currently active AI model (Azure AI Foundry or Ollama).
        /// GET /api/diagnostics/foundry
        /// </summary>
        [HttpGet("foundry")]
        public async Task<IActionResult> TestFoundry(CancellationToken ct)
        {
            var check = await CheckActiveAiModel(ct);
            return check.Ok ? Ok(check) : StatusCode(503, check);
        }

        /// <summary>
        /// Test Yahoo Finance URLs directly with raw response.
        /// GET /api/diagnostics/yahoo/{ticker}
        /// </summary>
        [HttpGet("yahoo/{ticker}")]
        public async Task<IActionResult> TestYahoo(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant();
            var results = new Dictionary<string, object>();

            // Percent-encode the ticker.exchange path segment — tickers with
            // special characters (M&M, BAJAJ-AUTO) break an unescaped URL path.
            var encodedSymbol = Uri.EscapeDataString($"{ticker}.NS");
            var priceUrl = $"https://query1.finance.yahoo.com/v8/finance/chart/{encodedSymbol}?interval=1d&range=1d";
            var chartUrl = $"https://query1.finance.yahoo.com/v8/finance/chart/{encodedSymbol}?interval=1d&range=6mo";
            var newsUrl  = $"https://query1.finance.yahoo.com/v1/finance/search?q={Uri.EscapeDataString(ticker)}&newsCount=5&quotesCount=0";

            results["url_price"]   = priceUrl;
            results["url_chart"]   = chartUrl;
            results["url_news"]    = newsUrl;

            var client = _httpFactory.CreateClient("YahooFinance");

            // Price test
            var sw = Stopwatch.StartNew();
            try
            {
                var r = await client.GetAsync(priceUrl, ct);
                var body = await r.Content.ReadAsStringAsync(ct);
                decimal price = 0;
                try
                {
                    var doc  = JsonDocument.Parse(body);
                    var meta = doc.RootElement.GetProperty("chart").GetProperty("result")[0].GetProperty("meta");
                    price = meta.TryGetProperty("regularMarketPrice", out var p) ? p.GetDecimal() : 0;
                }
                catch { }
                results["price"] = new { status = (int)r.StatusCode, ok = r.IsSuccessStatusCode, price_inr = price, elapsed_ms = sw.ElapsedMilliseconds };
            }
            catch (Exception ex) { results["price"] = new { ok = false, error = ex.Message }; }

            // News test
            sw.Restart();
            try
            {
                var r = await client.GetAsync(newsUrl, ct);
                var body = await r.Content.ReadAsStringAsync(ct);
                int newsCount = 0;
                try
                {
                    var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("news", out var n)) newsCount = n.GetArrayLength();
                }
                catch { }
                results["news"] = new { status = (int)r.StatusCode, ok = r.IsSuccessStatusCode, article_count = newsCount, elapsed_ms = sw.ElapsedMilliseconds };
            }
            catch (Exception ex) { results["news"] = new { ok = false, error = ex.Message }; }

            return Ok(new { ticker, checks = results, note = "All URLs use string interpolation — no {0} format bug" });
        }

        // ── Private check helpers ─────────────────────────────────────────────

        private async Task<CheckResult> CheckYahooPrice(string ticker, CancellationToken ct)
        {
            var sw  = Stopwatch.StartNew();
            // Critical: use string interpolation — NOT string.Format with {0}.
            // Also percent-encode the path segment for tickers like M&M.
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(ticker + ".NS")}?interval=1d&range=1d";
            try
            {
                var client = _httpFactory.CreateClient("YahooFinance");
                var resp   = await client.GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                    return CheckResult.Fail($"HTTP {(int)resp.StatusCode}", sw.ElapsedMilliseconds, url);

                var json  = await resp.Content.ReadAsStringAsync(ct);
                var doc   = JsonDocument.Parse(json);
                var price = doc.RootElement
                    .GetProperty("chart").GetProperty("result")[0]
                    .GetProperty("meta")
                    .GetProperty("regularMarketPrice").GetDecimal();

                return CheckResult.Pass($"₹{price:N2} for {ticker}.NS", sw.ElapsedMilliseconds, url);
            }
            catch (Exception ex)
            {
                return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, url);
            }
        }

        private async Task<CheckResult> CheckYahooChart(string ticker, CancellationToken ct)
        {
            var sw  = Stopwatch.StartNew();
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(ticker + ".NS")}?interval=1d&range=6mo";
            try
            {
                var client  = _httpFactory.CreateClient("YahooFinance");
                var resp    = await client.GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                    return CheckResult.Fail($"HTTP {(int)resp.StatusCode}", sw.ElapsedMilliseconds, url);

                var json       = await resp.Content.ReadAsStringAsync(ct);
                var doc        = JsonDocument.Parse(json);
                var closes     = doc.RootElement.GetProperty("chart").GetProperty("result")[0]
                                    .GetProperty("indicators").GetProperty("quote")[0]
                                    .GetProperty("close").GetArrayLength();

                return CheckResult.Pass($"{closes} daily bars for {ticker}.NS", sw.ElapsedMilliseconds, url);
            }
            catch (Exception ex)
            {
                return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, url);
            }
        }

        private async Task<CheckResult> CheckYahooNews(string ticker, CancellationToken ct)
        {
            var sw  = Stopwatch.StartNew();
            var url = $"https://query1.finance.yahoo.com/v1/finance/search?q={Uri.EscapeDataString(ticker)}&newsCount=5&quotesCount=0";
            try
            {
                var client = _httpFactory.CreateClient("YahooFinance");
                var resp   = await client.GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                    return CheckResult.Fail($"HTTP {(int)resp.StatusCode}", sw.ElapsedMilliseconds, url);

                var json  = await resp.Content.ReadAsStringAsync(ct);
                var doc   = JsonDocument.Parse(json);
                var count = doc.RootElement.TryGetProperty("news", out var n) ? n.GetArrayLength() : 0;
                return CheckResult.Pass($"{count} articles for {ticker}", sw.ElapsedMilliseconds, url);
            }
            catch (Exception ex)
            {
                return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, url);
            }
        }

        private async Task<CheckResult> CheckYahooSummary(string ticker, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            if (_ingestion is DataIngestionService dis)
            {
                try
                {
                    var (crumb, _) = await dis.GetYahooCrumbAsync(ct);
                    if (!string.IsNullOrEmpty(crumb))
                        return CheckResult.Pass($"Crumb obtained: {crumb[..Math.Min(8, crumb.Length)]}...", sw.ElapsedMilliseconds, "/v1/test/getcrumb");
                    return CheckResult.Fail("Crumb empty — quoteSummary will use chart fallback", sw.ElapsedMilliseconds, "/v1/test/getcrumb");
                }
                catch (Exception ex)
                {
                    return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, "/v1/test/getcrumb");
                }
            }
            return CheckResult.Fail("DataIngestionService not available", sw.ElapsedMilliseconds, "N/A");
        }

        private async Task<CheckResult> CheckActiveAiModel(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var active = _foundry.GetActiveModel();
                var label  = active != null
                    ? $"{active.DisplayName} ({active.Provider}/{active.ModelName})"
                    : "no model selected";

                var result = await _foundry.ChatAsync(
                    "You are a test assistant.",
                    "Reply with exactly: OK",
                    ct);

                bool failed = string.IsNullOrWhiteSpace(result) ||
                              result.StartsWith("AI summary unavailable", StringComparison.OrdinalIgnoreCase) ||
                              result.StartsWith("AI analysis unavailable", StringComparison.OrdinalIgnoreCase);

                if (failed)
                    return CheckResult.Fail($"[{label}] {result}", sw.ElapsedMilliseconds, "AI model /chat completion");

                return CheckResult.Pass(
                    $"[{label}] Response: {result[..Math.Min(30, result.Length)]}",
                    sw.ElapsedMilliseconds, "AI model /chat completion");
            }
            catch (Exception ex)
            {
                return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, "AI model /chat completion");
            }
        }

        private async Task<CheckResult> CheckLiveTicker(string ticker, CancellationToken ct)
        {
            var sw    = Stopwatch.StartNew();
            try
            {
                var stock = await _ingestion.GetStockAsync(ticker, ct);
                if (stock == null || stock.CurrentPrice <= 0)
                    return CheckResult.Fail($"{ticker} returned null or zero price", sw.ElapsedMilliseconds, "DataIngestionService.GetStockAsync");

                return CheckResult.Pass(
                    $"{ticker} = ₹{stock.CurrentPrice:N2} from {stock.PriceSource}",
                    sw.ElapsedMilliseconds,
                    "DataIngestionService.GetStockAsync");
            }
            catch (Exception ex)
            {
                return CheckResult.Fail(ex.Message, sw.ElapsedMilliseconds, "DataIngestionService.GetStockAsync");
            }
        }
    }

    public record CheckResult(bool Ok, string Message, long ElapsedMs, string Endpoint)
    {
        public static CheckResult Pass(string message, long ms, string endpoint) =>
            new(true,  message, ms, endpoint);
        public static CheckResult Fail(string message, long ms, string endpoint) =>
            new(false, message, ms, endpoint);
    }
}
