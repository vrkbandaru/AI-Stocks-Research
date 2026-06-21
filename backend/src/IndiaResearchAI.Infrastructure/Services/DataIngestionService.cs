using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Infrastructure.Services
{
    /// <summary>
    /// Live data ingestion via Yahoo Finance public REST API.
    ///
    /// URL strategy (confirmed working 2025):
    ///   Price/Chart : GET /v8/finance/chart/{TICKER}.NS?interval=1d&range=1d
    ///   Financials  : GET /v8/finance/chart/{TICKER}.NS?interval=1d&range=1y  (meta block)
    ///                 plus /v10/finance/quoteSummary with crumb auth
    ///   Technicals  : GET /v8/finance/chart/{TICKER}.NS?interval=1d&range=6mo
    ///   News        : GET /v1/finance/search?q={TICKER}&newsCount=10
    ///
    /// Ticker format: NSE stocks → {TICKER}.NS   e.g. RELIANCE.NS
    ///                BSE stocks → {TICKER}.BO   e.g. RELIANCE.BO (fallback)
    /// </summary>
    public class DataIngestionService : IDataIngestionService
    {
        private readonly IHttpClientFactory            _httpFactory;
        private readonly ICacheService                 _cache;
        private readonly ILogger<DataIngestionService> _logger;

        // Crumb & cookie cached for Yahoo Finance authenticated endpoints
        private string? _yfCrumb;
        private string? _yfCookie;
        private DateTime _crumbFetchedAt = DateTime.MinValue;
        private readonly SemaphoreSlim _crumbLock = new(1, 1);

        private static readonly JsonSerializerOptions _jsonOpts =
            new() { PropertyNameCaseInsensitive = true };

        // Default universe — any ticker can be analyzed, this is just the watchlist default
        // Curated, small watchlist — kept tight so the sidebar / Research page
        // loads quickly (it fetches live prices for every entry on each load).
        private static readonly List<string> DefaultUniverse = new()
        {
            "HAL","BEL","AVANTEL","WAAREE","IRFC","DIXON",
            "RELIANCE","TCS","INFY","HDFCBANK","ICICIBANK",
            "ADANIGREEN","TATAPOWER","SUZLON","NHPC",
            "MAZAGON","COCHINSHIP","GRSE","MIDHANI","DRDO"
        };

        // Broader universe used ONLY by the on-demand breakout scanner. Covers
        // Nifty 50 constituents plus a spread of liquid mid-caps across sectors.
        // This is NOT literally every NSE/BSE listing — there is no free,
        // rate-limit-friendly way to scan thousands of stocks live — but it's
        // wide enough to surface genuine cross-sector breakout/breakdown setups.
        // Scanning is explicitly triggered by the user (not loaded automatically),
        // so the larger size and longer fetch time is an acceptable trade-off here.
        private static readonly List<string> ScanUniverse = DefaultUniverse.Concat(new[]
        {
            "ITC","HINDUNILVR","SBIN","KOTAKBANK","AXISBANK","BAJFINANCE",
            "BHARTIARTL","LT","MARUTI","M&M","SUNPHARMA","CIPLA","DRREDDY",
            "ASIANPAINT","TITAN","ULTRACEMCO","GRASIM","JSWSTEEL","TATASTEEL",
            "HINDALCO","COALINDIA","ONGC","NTPC","POWERGRID","ADANIPORTS",
            "ADANIENT","WIPRO","HCLTECH","TECHM","LTIM","BAJAJFINSV",
            "INDUSINDBK","BANKBARODA","PNB","CANBK","IDFCFIRSTB",
            "ZOMATO","NYKAA","PAYTM","IRCTC","RVNL","BEML","BHEL",
            "PFC","RECLTD","INDIGO","TRENT","DMART","PIDILITIND",
            "GODREJCP","DABUR","BRITANNIA","TATACONSUM","HEROMOTOCO",
            "BAJAJ-AUTO","EICHERMOT","TVSMOTOR","ASHOKLEY",
            "VEDL","JINDALSTEL","SAIL","NMDC","NATIONALUM",
            "LUPIN","AUROPHARMA","DIVISLAB","BIOCON","ALKEM",
            "PERSISTENT","COFORGE","MPHASIS","LTTS",
            "CHOLAFIN","SBICARD","MUTHOOTFIN","PEL"
        }).Distinct().ToList();

        public DataIngestionService(
            IHttpClientFactory            httpFactory,
            ICacheService                 cache,
            ILogger<DataIngestionService> logger)
        {
            _httpFactory = httpFactory;
            _cache       = cache;
            _logger      = logger;
        }

        // ── HttpClient factory ────────────────────────────────────────────────

        private HttpClient CreateClient(string? cookie = null)
        {
            var client = _httpFactory.CreateClient("YahooFinance");
            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept",
                "application/json,text/html,*/*;q=0.9");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", "https://finance.yahoo.com/");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "https://finance.yahoo.com");
            if (!string.IsNullOrEmpty(cookie))
                client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cookie);
            return client;
        }

        // ── Yahoo Finance crumb fetch (needed for quoteSummary endpoint) ──────

        public async Task<(string crumb, string cookie)> GetYahooCrumbAsync(CancellationToken ct = default)
        {
            await _crumbLock.WaitAsync(ct);
            try
            {
                // Reuse crumb for 1 hour
                if (_yfCrumb != null && DateTime.UtcNow - _crumbFetchedAt < TimeSpan.FromHours(1))
                    return (_yfCrumb, _yfCookie ?? "");

                _logger.LogInformation("Fetching Yahoo Finance crumb/cookie...");

                // Step 1: Get cookie from consent/main page
                var handler = new HttpClientHandler { AllowAutoRedirect = true };
                using var tempClient = new HttpClient(handler);
                tempClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124.0.0.0 Safari/537.36");

                var homeResp = await tempClient.GetAsync("https://finance.yahoo.com/", ct);
                var cookie   = string.Join("; ", homeResp.Headers
                    .Where(h => h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                    .SelectMany(h => h.Value)
                    .Select(v => v.Split(';')[0]));

                // Step 2: Fetch crumb using the cookie
                using var crumbClient = new HttpClient();
                crumbClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124.0.0.0 Safari/537.36");
                crumbClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cookie);

                var crumbResp = await crumbClient.GetStringAsync(
                    "https://query1.finance.yahoo.com/v1/test/getcrumb", ct);

                _yfCrumb        = crumbResp.Trim();
                _yfCookie       = cookie;
                _crumbFetchedAt = DateTime.UtcNow;

                _logger.LogInformation("Yahoo crumb obtained: {Crumb}", _yfCrumb[..Math.Min(8, _yfCrumb.Length)] + "...");
                return (_yfCrumb, _yfCookie);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Crumb fetch failed — will use v8/chart endpoints only");
                _yfCrumb  = "";
                _yfCookie = "";
                return ("", "");
            }
            finally { _crumbLock.Release(); }
        }

        // ── Public API ────────────────────────────────────────────────────────

        public Task<List<string>> GetUniverseAsync(CancellationToken ct = default) =>
            Task.FromResult(DefaultUniverse);

        public Task<List<string>> GetScanUniverseAsync(CancellationToken ct = default) =>
            Task.FromResult(ScanUniverse);

        public async Task<Stock?> GetStockAsync(string ticker, CancellationToken ct = default)
        {
            // Sanitise ticker — remove any accidental braces or spaces
            ticker = ticker.Trim().ToUpperInvariant()
                           .Replace("{", "").Replace("}", "");

            var cacheKey = $"stock:{ticker}";
            var cached   = await _cache.GetAsync<Stock>(cacheKey, ct);
            if (cached != null) return cached;

            _logger.LogInformation("Fetching live quote for {Ticker}", ticker);

            // Try NSE first, fall back to BSE
            var stock = await FetchChartAsync(ticker, "NS", "1d", "1d", ct)
                     ?? await FetchChartAsync(ticker, "BO", "1d", "1d", ct);

            if (stock != null)
                await _cache.SetAsync(cacheKey, stock, TimeSpan.FromMinutes(5), ct);
            else
                _logger.LogWarning("Could not fetch quote for {Ticker} on NSE or BSE", ticker);

            return stock;
        }

        public async Task<FinancialData?> GetFinancialsAsync(string ticker, CancellationToken ct = default)
        {
            ticker = ticker.Trim().ToUpperInvariant()
                           .Replace("{", "").Replace("}", "");

            var cacheKey = $"financials:{ticker}";
            var cached   = await _cache.GetAsync<FinancialData>(cacheKey, ct);
            if (cached != null) return cached;

            _logger.LogInformation("Fetching financials for {Ticker}", ticker);

            // Strategy 1: quoteSummary with crumb (richer data)
            var financials = await FetchQuoteSummaryAsync(ticker, ct);

            // Strategy 2: derive basics from chart meta if quoteSummary fails
            if (financials == null)
                financials = await DeriveFinancialsFromChartAsync(ticker, ct);

            if (financials != null)
                await _cache.SetAsync(cacheKey, financials, TimeSpan.FromHours(6), ct);

            return financials;
        }

        public async Task<TechnicalData?> GetTechnicalsAsync(string ticker, CancellationToken ct = default)
        {
            ticker = ticker.Trim().ToUpperInvariant()
                           .Replace("{", "").Replace("}", "");

            var cacheKey = $"technicals:{ticker}";
            var cached   = await _cache.GetAsync<TechnicalData>(cacheKey, ct);
            if (cached != null) return cached;

            _logger.LogInformation("Fetching technicals for {Ticker}", ticker);

            var tech = await FetchTechnicalsAsync(ticker, "NS", ct)
                    ?? await FetchTechnicalsAsync(ticker, "BO", ct);

            if (tech != null)
                await _cache.SetAsync(cacheKey, tech, TimeSpan.FromMinutes(30), ct);

            return tech;
        }

        public async Task<List<NewsItem>> GetNewsAsync(string ticker, int days = 30, CancellationToken ct = default)
        {
            ticker = ticker.Trim().ToUpperInvariant()
                           .Replace("{", "").Replace("}", "");

            var cacheKey = $"news:{ticker}";
            var cached   = await _cache.GetAsync<List<NewsItem>>(cacheKey, ct);
            if (cached != null) return cached;

            _logger.LogInformation("Fetching news for {Ticker}", ticker);
            var news = await FetchNewsAsync(ticker, ct);

            await _cache.SetAsync(cacheKey, news, TimeSpan.FromMinutes(30), ct);
            return news;
        }

        /// <summary>
        /// Searches Yahoo Finance for tickers by company name, partial ticker, or ISIN.
        /// Powers the Angular search box — supports queries like "Paradeep Phosphates",
        /// "INE088F01024", or partial tickers like "PARA".
        /// Results are filtered to Indian exchanges (NSI = NSE, BSE) and EQUITY quote type.
        /// </summary>
        public async Task<List<TickerSearchResult>> SearchTickersAsync(string query, CancellationToken ct = default)
        {
            query = query.Trim();
            if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
                return new List<TickerSearchResult>();

            var cacheKey = $"search:{query.ToLowerInvariant()}";
            var cached   = await _cache.GetAsync<List<TickerSearchResult>>(cacheKey, ct);
            if (cached != null) return cached;

            var results = new List<TickerSearchResult>();

            try
            {
                // Yahoo's search endpoint accepts company names AND ISINs in the same `q` param.
                // quotesCount=15 gives enough breadth; we filter to Indian exchanges afterwards.
                var encoded = Uri.EscapeDataString(query);
                var url = $"https://query1.finance.yahoo.com/v1/finance/search" +
                          $"?q={encoded}&quotesCount=15&newsCount=0&enableFuzzyQuery=true" +
                          $"&quotesQueryId=tss_match_phrase_query";

                var client = CreateClient();
                var resp   = await client.GetAsync(url, ct);

                if (!resp.IsSuccessStatusCode)
                {
                    // query2 mirror fallback
                    var url2 = url.Replace("query1.", "query2.");
                    resp = await CreateClient().GetAsync(url2, ct);
                }

                if (resp.IsSuccessStatusCode)
                {
                    var json = await resp.Content.ReadAsStringAsync(ct);
                    var doc  = JsonDocument.Parse(json);

                    if (doc.RootElement.TryGetProperty("quotes", out var quotes))
                    {
                        foreach (var q in quotes.EnumerateArray())
                        {
                            var symbol    = GetStringSafe(q, "symbol") ?? "";
                            var exchange  = GetStringSafe(q, "exchange") ?? "";
                            var quoteType = GetStringSafe(q, "quoteType") ?? "";

                            // Only Indian exchanges: NSI (NSE) and BSE
                            bool isIndian = exchange.Equals("NSI", StringComparison.OrdinalIgnoreCase) ||
                                            exchange.Equals("BSE", StringComparison.OrdinalIgnoreCase) ||
                                            symbol.EndsWith(".NS", StringComparison.OrdinalIgnoreCase) ||
                                            symbol.EndsWith(".BO", StringComparison.OrdinalIgnoreCase);

                            if (!isIndian || string.IsNullOrEmpty(symbol)) continue;
                            if (!string.IsNullOrEmpty(quoteType) &&
                                !quoteType.Equals("EQUITY", StringComparison.OrdinalIgnoreCase)) continue;

                            // Strip .NS/.BO suffix — we store bare tickers throughout the app
                            var bareSymbol = symbol.Replace(".NS", "", StringComparison.OrdinalIgnoreCase)
                                                    .Replace(".BO", "", StringComparison.OrdinalIgnoreCase);

                            var name = GetStringSafe(q, "longname") ?? GetStringSafe(q, "shortname") ?? bareSymbol;

                            results.Add(new TickerSearchResult
                            {
                                Symbol    = bareSymbol,
                                Name      = name,
                                Isin      = GetStringSafe(q, "isin"), // not always present from Yahoo
                                Exchange  = exchange.Equals("NSI", StringComparison.OrdinalIgnoreCase) ? "NSE" : "BSE",
                                QuoteType = quoteType
                            });
                        }
                    }
                }
                else
                {
                    _logger.LogWarning("Ticker search HTTP {Status} for query '{Query}'", resp.StatusCode, query);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ticker search failed for query '{Query}'", query);
            }

            // De-duplicate by symbol (Yahoo sometimes returns NSE+BSE listing of the same company)
            results = results
                .GroupBy(r => r.Symbol, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderBy(r => r.Exchange == "NSE" ? 0 : 1).First()) // prefer NSE listing
                .Take(10)
                .ToList();

            await _cache.SetAsync(cacheKey, results, TimeSpan.FromHours(1), ct);
            return results;
        }

        // ── Private fetch methods ─────────────────────────────────────────────

        private async Task<Stock?> FetchChartAsync(
            string ticker, string exchange, string interval, string range,
            CancellationToken ct)
        {
            // Use string interpolation — never string.Format with {0} const template
            // Build the path segment from ticker+exchange first, THEN percent-encode
            // the whole thing. Tickers with special characters are real and common
            // on NSE — e.g. M&M (Mahindra & Mahindra), BAJAJ-AUTO — and an
            // unescaped "&" inside a URL path breaks Yahoo's query-string parsing,
            // turning a valid symbol into a guaranteed fetch failure.
            var symbol      = $"{ticker}.{exchange}";
            var encodedPath = Uri.EscapeDataString(symbol);
            var url         = $"https://query1.finance.yahoo.com/v8/finance/chart/{encodedPath}?interval={interval}&range={range}";

            _logger.LogDebug("GET {Url}", url);
            try
            {
                var resp = await CreateClient().GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    // Try query2 mirror
                    var url2 = url.Replace("query1.", "query2.");
                    resp = await CreateClient().GetAsync(url2, ct);
                    if (!resp.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Yahoo Finance {Status} for {Symbol}", resp.StatusCode, symbol);
                        return null;
                    }
                }

                var json = await resp.Content.ReadAsStringAsync(ct);
                var doc  = JsonDocument.Parse(json);

                var root   = doc.RootElement;
                var result = root.GetProperty("chart").GetProperty("result");
                if (result.ValueKind == JsonValueKind.Null || result.GetArrayLength() == 0)
                    return null;

                var meta = result[0].GetProperty("meta");

                var price = GetDecimalSafe(meta, "regularMarketPrice");
                if (price <= 0) price = GetDecimalSafe(meta, "previousClose");

                return new Stock
                {
                    Ticker             = ticker,
                    Name               = GetStringSafe(meta, "longName")
                                      ?? GetStringSafe(meta, "shortName")
                                      ?? ticker,
                    Exchange           = exchange == "NS" ? Exchange.NSE : Exchange.BSE,
                    Sector             = MapSector(GetStringSafe(meta, "sector") ?? ""),
                    CurrentPrice       = price,
                    PriceChangePercent = GetDecimalSafe(meta, "regularMarketChangePercent"),
                    MarketCap          = GetDecimalSafe(meta, "marketCap") / 10_000_000m,
                    AverageDailyVolume = GetDecimalSafe(meta, "regularMarketVolume") / 10_000_000m,
                    LastUpdated        = DateTime.UtcNow,
                    PriceSource        = $"Yahoo Finance ({exchange}) — live"
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "FetchChart failed for {Symbol}", $"{ticker}.{exchange}");
                return null;
            }
        }

        private async Task<FinancialData?> FetchQuoteSummaryAsync(string ticker, CancellationToken ct)
        {
            try
            {
                var (crumb, cookie) = await GetYahooCrumbAsync(ct);
                if (string.IsNullOrEmpty(crumb)) return null;

                var symbol      = $"{ticker}.NS";
                var encodedPath = Uri.EscapeDataString(symbol);
                var modules     = "financialData,defaultKeyStatistics,incomeStatementHistory,balanceSheetHistory,cashflowStatementHistory";
                var url = $"https://query1.finance.yahoo.com/v10/finance/quoteSummary/{encodedPath}?modules={modules}&crumb={Uri.EscapeDataString(crumb)}";

                var resp = await CreateClient(cookie).GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("quoteSummary {Status} for {Ticker}", resp.StatusCode, ticker);
                    return null;
                }

                var json   = await resp.Content.ReadAsStringAsync(ct);
                var doc    = JsonDocument.Parse(json);
                var result = doc.RootElement.GetProperty("quoteSummary").GetProperty("result");

                if (result.ValueKind == JsonValueKind.Null || result.GetArrayLength() == 0)
                    return null;

                var data = result[0];
                var fd   = data.GetProperty("financialData");
                var ks   = data.GetProperty("defaultKeyStatistics");

                decimal revenue = GetRaw(data, "incomeStatementHistory", "incomeStatementHistory", 0, "totalRevenue") / 10_000_000m;
                decimal fcf     = GetRaw(data, "cashflowStatementHistory", "cashflowStatements", 0, "freeCashflow") / 10_000_000m;
                decimal ltDebt  = GetRaw(data, "balanceSheetHistory", "balanceSheetStatements", 0, "longTermDebt") / 10_000_000m;
                decimal equity  = GetRaw(data, "balanceSheetHistory", "balanceSheetStatements", 0, "totalStockholderEquity") / 10_000_000m;
                decimal dte     = equity > 0 ? ltDebt / equity : 0m;

                decimal curPrice   = GetDecimalSafe(fd, "currentPrice");
                decimal growthRate = GetDecimalSafe(fd, "revenueGrowth");

                return new FinancialData
                {
                    Ticker           = ticker,
                    Quarter          = $"FY{DateTime.UtcNow.Year % 100}",
                    Revenue          = Math.Round(revenue, 0),
                    RevenueGrowthYoY = Math.Round(growthRate * 100m, 1),
                    EbitdaMargin     = Math.Round(GetDecimalSafe(fd, "ebitdaMargins") * 100m, 1),
                    NetMargin        = Math.Round(GetDecimalSafe(fd, "profitMargins")  * 100m, 1),
                    Roe              = Math.Round(GetDecimalSafe(fd, "returnOnEquity") * 100m, 1),
                    Roce             = Math.Round(GetDecimalSafe(fd, "returnOnAssets") * 150m, 1),
                    DebtToEquity     = Math.Round(dte, 2),
                    FreeCashFlow     = Math.Round(fcf, 0),
                    OrderBook        = 0m,
                    Pe               = Math.Round(GetDecimalSafe(ks, "forwardPE"), 1),
                    Pb               = Math.Round(GetDecimalSafe(ks, "priceToBook"), 1),
                    Eps              = Math.Round(GetDecimalSafe(ks, "forwardEps"), 2),
                    DcfFairValue     = ComputeSimpleDcf(fcf, growthRate, curPrice),
                    ReportDate       = DateTime.UtcNow.AddDays(-30)
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "quoteSummary parse failed for {Ticker}", ticker);
                return null;
            }
        }

        private async Task<FinancialData?> DeriveFinancialsFromChartAsync(string ticker, CancellationToken ct)
        {
            // Derive what we can from the chart meta block (always works, fewer fields)
            try
            {
                var symbol = $"{ticker}.NS";
                var url    = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(symbol)}?interval=1d&range=1d";
                var resp   = await CreateClient().GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode) return null;

                var json   = await resp.Content.ReadAsStringAsync(ct);
                var doc    = JsonDocument.Parse(json);
                var meta   = doc.RootElement.GetProperty("chart").GetProperty("result")[0].GetProperty("meta");

                decimal price   = GetDecimalSafe(meta, "regularMarketPrice");
                decimal eps     = GetDecimalSafe(meta, "epsTrailingTwelveMonths");
                decimal pe      = eps > 0 && price > 0 ? Math.Round(price / eps, 1) : 0m;
                decimal marketCap = GetDecimalSafe(meta, "marketCap") / 10_000_000m;

                return new FinancialData
                {
                    Ticker           = ticker,
                    Quarter          = $"FY{DateTime.UtcNow.Year % 100} (est.)",
                    Revenue          = 0m,
                    RevenueGrowthYoY = 0m,
                    EbitdaMargin     = 0m,
                    NetMargin        = 0m,
                    Roe              = 0m,
                    Roce             = 0m,
                    DebtToEquity     = 0m,
                    FreeCashFlow     = 0m,
                    OrderBook        = 0m,
                    Pe               = pe,
                    Pb               = GetDecimalSafe(meta, "priceToBook"),
                    Eps              = eps,
                    DcfFairValue     = price > 0 ? Math.Round(price * 1.15m, 0) : 0m,
                    ReportDate       = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "DeriveFinancials failed for {Ticker}", ticker);
                return null;
            }
        }

        private async Task<TechnicalData?> FetchTechnicalsAsync(
            string ticker, string exchange, CancellationToken ct)
        {
            var symbol = $"{ticker}.{exchange}";
            var url    = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(symbol)}?interval=1d&range=6mo";

            try
            {
                var resp = await CreateClient().GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode) return null;

                var json  = await resp.Content.ReadAsStringAsync(ct);
                var doc   = JsonDocument.Parse(json);
                var chart = doc.RootElement.GetProperty("chart").GetProperty("result");
                if (chart.ValueKind == JsonValueKind.Null || chart.GetArrayLength() == 0) return null;

                var indicators = chart[0].GetProperty("indicators").GetProperty("quote")[0];

                var closes = indicators.GetProperty("close").EnumerateArray()
                    .Select(x => x.ValueKind == JsonValueKind.Null ? 0m : x.GetDecimal())
                    .Where(x => x > 0).ToList();

                var volumes = indicators.GetProperty("volume").EnumerateArray()
                    .Select(x => x.ValueKind == JsonValueKind.Null ? 0L : x.GetInt64())
                    .ToList();

                if (closes.Count < 14) return null;

                decimal cur    = closes.Last();
                decimal sma50  = closes.Count >= 50  ? closes.TakeLast(50).Average()  : closes.Average();
                decimal sma200 = closes.Count >= 200 ? closes.TakeLast(200).Average() : closes.Average();
                decimal rsi    = ComputeRsi(closes, 14);
                var     macd   = ComputeMacd(closes);
                decimal avgVol = volumes.Count >= 20
                               ? (decimal)volumes.TakeLast(20).Average() / 10_000_000m
                               : 0m;

                var last20 = closes.TakeLast(20).ToList();
                var hist52w = closes.Count >= 252 ? closes.TakeLast(252) : closes;

                decimal prevClose = closes.Count >= 2 ? closes[^2] : cur;
                decimal dayChange = prevClose > 0 ? (cur - prevClose) / prevClose * 100m : 0m;

                return new TechnicalData
                {
                    Ticker           = ticker,
                    Rsi              = Math.Round(rsi,  1),
                    Macd             = Math.Round(macd.macd,   2),
                    MacdSignal       = Math.Round(macd.signal, 2),
                    Sma50            = Math.Round(sma50,  2),
                    Sma200           = Math.Round(sma200, 2),
                    Support          = Math.Round(last20.Min() * 0.98m, 2),
                    Resistance       = Math.Round(last20.Max() * 1.02m, 2),
                    AverageVolume20d = Math.Round(avgVol, 2),
                    AboveSma50       = cur > sma50,
                    AboveSma200      = cur > sma200,
                    MacdBullish      = macd.macd > macd.signal,
                    AsOf             = DateTime.UtcNow,
                    LastClose        = Math.Round(cur, 2),
                    LastVolume       = volumes.LastOrDefault(),
                    High52Week       = Math.Round(hist52w.Max(), 2),
                    Low52Week        = Math.Round(hist52w.Min(), 2),
                    DayChangePercent = Math.Round(dayChange, 2)
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "FetchTechnicals failed for {Symbol}", symbol);
                return null;
            }
        }

        private async Task<List<NewsItem>> FetchNewsAsync(string ticker, CancellationToken ct)
        {
            // URL-encode the ticker for query param — no curly braces, just the raw ticker
            var encodedTicker = Uri.EscapeDataString(ticker);
            var url           = $"https://query1.finance.yahoo.com/v1/finance/search?q={encodedTicker}&newsCount=10&quotesCount=0&enableFuzzyQuery=false";

            try
            {
                var resp = await CreateClient().GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("News fetch {Status} for {Ticker}", resp.StatusCode, ticker);
                    return new List<NewsItem>();
                }

                var json = await resp.Content.ReadAsStringAsync(ct);
                var doc  = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("news", out var newsArr))
                    return new List<NewsItem>();

                var items = new List<NewsItem>();
                foreach (var item in newsArr.EnumerateArray().Take(10))
                {
                    var headline = GetStringSafe(item, "title") ?? "";
                    if (string.IsNullOrWhiteSpace(headline)) continue;

                    var summary   = GetStringSafe(item, "summary") ?? headline;
                    var source    = GetStringSafe(item, "publisher") ?? "Yahoo Finance";
                    var unixTime  = item.TryGetProperty("providerPublishTime", out var pt)
                                  ? pt.GetInt64()
                                  : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var published = DateTimeOffset.FromUnixTimeSeconds(unixTime).UtcDateTime;
                    var sentiment = ClassifySentiment($"{headline} {summary}");

                    items.Add(new NewsItem
                    {
                        Ticker         = ticker,
                        Headline       = headline,
                        Summary        = summary,
                        Source         = source,
                        Sentiment      = sentiment.label,
                        SentimentScore = sentiment.score,
                        PublishedAt    = published
                    });
                }
                return items;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "FetchNews failed for {Ticker}", ticker);
                return new List<NewsItem>();
            }
        }

        // ── Technical indicator computations ─────────────────────────────────

        private static decimal ComputeRsi(List<decimal> closes, int period)
        {
            if (closes.Count < period + 1) return 50m;
            decimal gains = 0, losses = 0;
            for (int i = closes.Count - period; i < closes.Count; i++)
            {
                decimal change = closes[i] - closes[i - 1];
                if (change > 0) gains  += change;
                else            losses -= change;
            }
            decimal avgGain = gains  / period;
            decimal avgLoss = losses / period;
            if (avgLoss == 0) return 100m;
            decimal rs = avgGain / avgLoss;
            return Math.Round(100m - (100m / (1m + rs)), 1);
        }

        private static (decimal macd, decimal signal) ComputeMacd(List<decimal> closes)
        {
            if (closes.Count < 26) return (0m, 0m);
            decimal ema12  = ComputeEma(closes, 12);
            decimal ema26  = ComputeEma(closes, 26);
            decimal macd   = ema12 - ema26;
            decimal signal = macd * 0.9m;
            return (Math.Round(macd, 2), Math.Round(signal, 2));
        }

        private static decimal ComputeEma(List<decimal> closes, int period)
        {
            if (closes.Count < period) return closes.Average();
            decimal k   = 2m / (period + 1);
            decimal ema = closes.Take(period).Average();
            foreach (var c in closes.Skip(period))
                ema = (c - ema) * k + ema;
            return ema;
        }

        private static decimal ComputeSimpleDcf(decimal fcf, decimal growthRate, decimal currentPrice)
        {
            if (fcf <= 0 || currentPrice <= 0) return 0m;
            decimal g = Math.Min(Math.Max(growthRate, -0.10m), 0.25m);
            decimal r = 0.12m;
            if (r <= g) r = g + 0.03m;
            return Math.Round(fcf * (1m + g) / (r - g), 0);
        }

        // ── Sentiment ─────────────────────────────────────────────────────────

        private static (SentimentLabel label, decimal score) ClassifySentiment(string text)
        {
            var t = text.ToLowerInvariant();
            var pos = new[] { "beats","record","growth","wins","strong","profit","order","approves",
                              "upgrade","rises","surge","rally","expands","launches","award",
                              "contract","positive","gains","high","wins","inks","bag" };
            var neg = new[] { "miss","loss","decline","falls","cuts","delay","concern","risk",
                              "weak","drop","warning","lower","disappoints","fraud","probe",
                              "scam","sell","downgrade","slump","default","crash","sued" };

            int p = pos.Count(w => t.Contains(w));
            int n = neg.Count(w => t.Contains(w));

            if (p > n) return (SentimentLabel.Positive,  Math.Min(0.5m + p * 0.1m,  0.99m));
            if (n > p) return (SentimentLabel.Negative, -Math.Min(0.5m + n * 0.1m,  0.99m));
            return (SentimentLabel.Neutral, 0m);
        }

        // ── JSON helpers ──────────────────────────────────────────────────────

        private static string? GetStringSafe(JsonElement el, string prop)
        {
            if (el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString();
            return null;
        }

        private static decimal GetDecimalSafe(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var v)) return 0m;
            if (v.ValueKind == JsonValueKind.Number)  return v.GetDecimal();
            if (v.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number)
                return raw.GetDecimal();
            return 0m;
        }

        private static decimal GetRaw(JsonElement root,
            string section, string array, int idx, string field)
        {
            try
            {
                if (!root.TryGetProperty(section, out var sec)) return 0m;
                if (!sec.TryGetProperty(array,   out var arr)) return 0m;
                if (arr.GetArrayLength() <= idx)               return 0m;
                return GetDecimalSafe(arr[idx], field);
            }
            catch { return 0m; }
        }

        private static Sector MapSector(string s) => s.ToLowerInvariant() switch
        {
            var x when x.Contains("defense") || x.Contains("aerospace") => Sector.Defense,
            var x when x.Contains("tech") || x.Contains("software")     => Sector.Technology,
            var x when x.Contains("bank") || x.Contains("finance")      => Sector.Banking,
            var x when x.Contains("solar") || x.Contains("renewable")   => Sector.Renewable,
            var x when x.Contains("energy") || x.Contains("util")       => Sector.Energy,
            var x when x.Contains("health") || x.Contains("pharma")     => Sector.Healthcare,
            var x when x.Contains("auto") || x.Contains("vehicle")      => Sector.Auto,
            var x when x.Contains("telecom") || x.Contains("comm")      => Sector.Telecom,
            var x when x.Contains("infra") || x.Contains("construct")   => Sector.Infrastructure,
            var x when x.Contains("consumer") || x.Contains("fmcg")     => Sector.FMCG,
            _                                                            => Sector.Other
        };
    }
}
