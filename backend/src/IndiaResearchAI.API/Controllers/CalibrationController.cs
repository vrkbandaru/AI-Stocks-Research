using IndiaResearchAI.API.Extensions;
using IndiaResearchAI.Core.DTOs;
using IndiaResearchAI.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace IndiaResearchAI.API.Controllers
{
    /// <summary>
    /// Powers the "Track Record" / calibration dashboard — historical hit-rate
    /// of past Buy/Hold/Sell calls, graded against what the price actually did
    /// 7/30/90 days later. This is the credibility layer: it turns "the AI
    /// thinks this is a Buy" into "this system's Buy calls have been right
    /// X% of the time" — with the sample size always shown alongside the
    /// percentage, since a hit rate from 3 calls means something very
    /// different from one based on 300.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class CalibrationController : ControllerBase
    {
        private readonly ICalibrationService _calibration;
        private readonly ILogger<CalibrationController> _logger;

        public CalibrationController(ICalibrationService calibration, ILogger<CalibrationController> logger)
        {
            _calibration = calibration;
            _logger      = logger;
        }

        /// <summary>
        /// Full calibration dashboard: hit rate by horizon, by recommendation,
        /// and a feed of recently-graded checkpoints.
        /// GET /api/calibration/dashboard
        /// </summary>
        [HttpGet("dashboard")]
        [ProducesResponseType(typeof(ApiResponse<CalibrationDashboardDto>), 200)]
        public async Task<IActionResult> GetDashboard(CancellationToken ct)
        {
            var dashboard = await _calibration.GetDashboardAsync(ct);
            return Ok(new ApiResponse<CalibrationDashboardDto>(true, dashboard.ToDto()));
        }

        /// <summary>
        /// Manually trigger a grading pass instead of waiting for the hourly
        /// background job — useful right after deploying or for demos.
        /// POST /api/calibration/run-now
        /// </summary>
        [HttpPost("run-now")]
        public async Task<IActionResult> RunNow(CancellationToken ct)
        {
            _logger.LogInformation("Manual calibration run triggered via API");
            var graded = await _calibration.RunDueChecksAsync(ct);
            return Ok(new { success = true, gradedCount = graded });
        }
    }
}
