using IndiaResearchAI.API.Extensions;
using IndiaResearchAI.API.Hubs;
using IndiaResearchAI.Core.DTOs;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace IndiaResearchAI.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class ResearchController : ControllerBase
    {
        private readonly IOrchestratorAgent      _orchestrator;
        private readonly IReportRepository       _reports;
        private readonly IDataIngestionService   _ingestion;
        private readonly IHubContext<ResearchHub> _hub;
        private readonly ILogger<ResearchController> _logger;

        public ResearchController(
            IOrchestratorAgent orchestrator,
            IReportRepository reports,
            IDataIngestionService ingestion,
            IHubContext<ResearchHub> hub,
            ILogger<ResearchController> logger)
        {
            _orchestrator = orchestrator;
            _reports      = reports;
            _ingestion    = ingestion;
            _hub          = hub;
            _logger       = logger;
        }

        private static string SanitiseTicker(string ticker) =>
            ticker.Trim().ToUpperInvariant()
                  .Replace("{","").Replace("}","")
                  .Replace("/","").Replace("\\","");

        /// <summary>Returns all stocks in the universe with live prices</summary>
        [HttpGet("universe")]
        [ProducesResponseType(typeof(ApiResponse<List<StockSummaryDto>>), 200)]
        public async Task<IActionResult> GetUniverse(CancellationToken ct)
        {
            var tickers   = await _ingestion.GetUniverseAsync(ct);
            var summaries = new List<StockSummaryDto>();

            // Fetch prices for universe in parallel (up to 5 at a time to avoid rate limiting)
            var semaphore = new SemaphoreSlim(5);
            var tasks = tickers.Select(async ticker =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    var stock  = await _ingestion.GetStockAsync(ticker, ct);
                    var latest = await _reports.GetLatestAsync(ticker, ct);

                    return stock != null
                        ? new StockSummaryDto(
                            ticker,
                            stock.Name,
                            stock.Exchange.ToString(),
                            stock.Sector.ToString(),
                            stock.CurrentPrice,
                            stock.PriceChangePercent,
                            latest?.Recommendation.ToString() ?? "Pending",
                            latest?.ConfidencePercent ?? 0m,
                            latest?.GeneratedAt)
                        : null;
                }
                finally { semaphore.Release(); }
            });

            var results = await Task.WhenAll(tasks);
            summaries = results.Where(s => s != null).Select(s => s!).ToList();

            return Ok(new ApiResponse<List<StockSummaryDto>>(true, summaries));
        }

        /// <summary>Run full 12-agent analysis pipeline for a ticker</summary>
        [HttpPost("analyze")]
        [ProducesResponseType(typeof(ApiResponse<StockReportDto>), 200)]
        [ProducesResponseType(typeof(ApiResponse<object>), 400)]
        public async Task<IActionResult> Analyze(
            [FromBody] RunAnalysisRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Ticker))
                return BadRequest(new ApiResponse<object>(false, null, "Ticker is required"));

            var ticker = SanitiseTicker(request.Ticker);
            if (string.IsNullOrEmpty(ticker))
                return BadRequest(new ApiResponse<object>(false, null, "Invalid ticker format"));

            _logger.LogInformation("Analysis requested for {Ticker}", ticker);
            var runId = Guid.NewGuid().ToString("N")[..8];

            var progress = new Progress<PipelineStatus>(async status =>
            {
                try { await _hub.SendPipelineUpdate(runId, status.ToDto()); }
                catch (Exception ex) { _logger.LogWarning(ex, "SignalR push failed for run {RunId}", runId); }
            });

            var report = await _orchestrator.RunPipelineAsync(ticker, progress, ct);

            if (report.IsComplete)
            {
                try { await _hub.SendReportComplete(runId, report.ToDto()); }
                catch (Exception ex) { _logger.LogWarning(ex, "SignalR complete push failed"); }
            }

            return Ok(new ApiResponse<StockReportDto>(true, report.ToDto()));
        }

        /// <summary>Batch analysis for multiple tickers</summary>
        [HttpPost("batch")]
        [ProducesResponseType(typeof(ApiResponse<List<StockReportDto>>), 200)]
        public async Task<IActionResult> Batch(
            [FromBody] BatchAnalysisRequest request, CancellationToken ct)
        {
            if (request.Tickers == null || !request.Tickers.Any())
                return BadRequest(new ApiResponse<object>(false, null, "At least one ticker required"));

            var tickers = request.Tickers.Select(SanitiseTicker).Where(t => !string.IsNullOrEmpty(t)).ToList();
            var reports = await _orchestrator.RunBatchAsync(tickers, ct);
            return Ok(new ApiResponse<List<StockReportDto>>(true, reports.Select(r => r.ToDto()).ToList()));
        }

        /// <summary>Get latest cached report for a ticker</summary>
        [HttpGet("{ticker}/latest")]
        [ProducesResponseType(typeof(ApiResponse<StockReportDto>), 200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> GetLatest(string ticker, CancellationToken ct)
        {
            ticker = SanitiseTicker(ticker);
            var report = await _reports.GetLatestAsync(ticker, ct);
            if (report == null)
                return NotFound(new ApiResponse<object>(false, null, $"No report found for {ticker}. Run an analysis first."));
            return Ok(new ApiResponse<StockReportDto>(true, report.ToDto()));
        }

        /// <summary>Get report by ID</summary>
        [HttpGet("reports/{id}")]
        [ProducesResponseType(typeof(ApiResponse<StockReportDto>), 200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> GetReport(string id, CancellationToken ct)
        {
            var report = await _reports.GetByIdAsync(id, ct);
            if (report == null)
                return NotFound(new ApiResponse<object>(false, null, "Report not found"));
            return Ok(new ApiResponse<StockReportDto>(true, report.ToDto()));
        }

        /// <summary>Get all reports (paginated)</summary>
        [HttpGet("reports")]
        [ProducesResponseType(typeof(ApiResponse<List<StockReportDto>>), 200)]
        public async Task<IActionResult> GetAllReports(
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            var reports = await _reports.GetAllAsync(page, pageSize, ct);
            return Ok(new ApiResponse<List<StockReportDto>>(true, reports.Select(r => r.ToDto()).ToList()));
        }

        /// <summary>Get live quote for a ticker</summary>
        [HttpGet("{ticker}/quote")]
        public async Task<IActionResult> GetQuote(string ticker, CancellationToken ct)
        {
            ticker = SanitiseTicker(ticker);
            var stock = await _ingestion.GetStockAsync(ticker, ct);
            if (stock == null || stock.CurrentPrice <= 0)
                return NotFound(new ApiResponse<object>(false, null,
                    $"'{ticker}' not found on NSE or BSE. " +
                    "Verify the ticker symbol at nseindia.com or bseindia.com"));

            return Ok(new ApiResponse<object>(true, new
            {
                stock.Ticker, stock.Name, stock.CurrentPrice, stock.PriceChangePercent,
                stock.MarketCap, Exchange = stock.Exchange.ToString(),
                Sector = stock.Sector.ToString(), stock.AverageDailyVolume,
                stock.LastUpdated, stock.PriceSource
            }));
        }

        /// <summary>Get live news for a ticker</summary>
        [HttpGet("{ticker}/news")]
        public async Task<IActionResult> GetNews(
            string ticker, [FromQuery] int days = 30, CancellationToken ct = default)
        {
            ticker = SanitiseTicker(ticker);
            var news = await _ingestion.GetNewsAsync(ticker, days, ct);
            return Ok(new ApiResponse<List<NewsItemDto>>(true,
                news.Select(n => new NewsItemDto(
                    n.Id, n.Ticker, n.Headline, n.Summary,
                    n.Source, n.Sentiment.ToString(), n.SentimentScore, n.PublishedAt))
                .ToList()));
        }

        /// <summary>
        /// Search for any NSE/BSE stock by company name, ticker, or ISIN.
        /// Used by the Angular search box — supports queries like "Paradeep Phosphates",
        /// "INE088F01024", or partial tickers like "PARA". Not limited to the default universe.
        /// </summary>
        [HttpGet("search")]
        [ProducesResponseType(typeof(ApiResponse<List<TickerSearchResultDto>>), 200)]
        public async Task<IActionResult> SearchTickers([FromQuery] string q, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
                return Ok(new ApiResponse<List<TickerSearchResultDto>>(true, new List<TickerSearchResultDto>()));

            var results = await _ingestion.SearchTickersAsync(q.Trim(), ct);
            return Ok(new ApiResponse<List<TickerSearchResultDto>>(true,
                results.Select(r => new TickerSearchResultDto(
                    r.Symbol, r.Name, r.Isin, r.Exchange, r.QuoteType)).ToList()));
        }
    }
}
