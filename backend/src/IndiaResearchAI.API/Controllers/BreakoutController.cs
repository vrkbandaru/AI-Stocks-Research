using IndiaResearchAI.API.Extensions;
using IndiaResearchAI.Core.DTOs;
using IndiaResearchAI.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace IndiaResearchAI.API.Controllers
{
    /// <summary>
    /// Powers the "Breakouts" tab — screens NSE/BSE stocks for technical
    /// breakout (bullish) and breakdown (bearish) setups.
    ///
    /// This is a technical pattern screen only. It does not predict outcomes,
    /// and breakouts can fail (a "false breakout" is a normal, common event).
    /// Every candidate includes its confirming/contradicting evidence and a
    /// suggested stop-loss so the signal's strength — and its risk — are both
    /// visible, not just a bare directional call.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class BreakoutController : ControllerBase
    {
        private readonly IBreakoutScannerAgent _scanner;
        private readonly ILogger<BreakoutController> _logger;

        public BreakoutController(IBreakoutScannerAgent scanner, ILogger<BreakoutController> logger)
        {
            _scanner = scanner;
            _logger  = logger;
        }

        /// <summary>
        /// Run a breakout/breakdown scan across the default scan universe
        /// (or a custom ticker list) and return both bullish and bearish candidates.
        /// GET /api/breakout/scan?minSignalScore=60
        /// </summary>
        [HttpGet("scan")]
        [ProducesResponseType(typeof(ApiResponse<BreakoutScanResultDto>), 200)]
        public async Task<IActionResult> Scan(
            [FromQuery] int minSignalScore = 60,
            CancellationToken ct = default)
        {
            _logger.LogInformation("Breakout scan requested — minSignalScore={MinScore}", minSignalScore);

            var result = await _scanner.ScanAsync(
                tickers: null,
                minSignalScore: Math.Clamp(minSignalScore, 0, 100),
                progress: null,
                ct: ct);

            return Ok(new ApiResponse<BreakoutScanResultDto>(true, result.ToDto()));
        }

        /// <summary>
        /// Run a breakout/breakdown scan over a custom ticker list — e.g. your
        /// own watchlist instead of the default broad universe.
        /// POST /api/breakout/scan { "tickers": ["RELIANCE","TCS"], "minSignalScore": 50 }
        /// </summary>
        [HttpPost("scan")]
        [ProducesResponseType(typeof(ApiResponse<BreakoutScanResultDto>), 200)]
        public async Task<IActionResult> ScanCustom(
            [FromBody] BreakoutScanApiRequest request,
            CancellationToken ct)
        {
            var tickers = request.Tickers?
                .Select(t => t.Trim().ToUpperInvariant())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .ToList();

            _logger.LogInformation(
                "Custom breakout scan requested — {Count} tickers, minSignalScore={MinScore}",
                tickers?.Count ?? 0, request.MinSignalScore);

            var result = await _scanner.ScanAsync(
                tickers: tickers,
                minSignalScore: Math.Clamp(request.MinSignalScore, 0, 100),
                progress: null,
                ct: ct);

            return Ok(new ApiResponse<BreakoutScanResultDto>(true, result.ToDto()));
        }
    }
}
