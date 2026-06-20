using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace IndiaResearchAI.API.Controllers
{
    /// <summary>
    /// Powers the AI model selector dropdown in the Angular UI.
    /// Lists every configured provider/model with live availability,
    /// and lets the user switch the active model used by all agents.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class AiModelsController : ControllerBase
    {
        private readonly IAiCompletionService _aiService;
        private readonly ILogger<AiModelsController> _logger;

        public AiModelsController(IAiCompletionService aiService, ILogger<AiModelsController> logger)
        {
            _aiService = aiService;
            _logger    = logger;
        }

        /// <summary>GET /api/aimodels — list all models across all providers with availability</summary>
        [HttpGet]
        public async Task<IActionResult> GetModels(CancellationToken ct)
        {
            var models = await _aiService.GetAvailableModelsAsync(ct);
            var active = _aiService.GetActiveModel();
            return Ok(new
            {
                success = true,
                data = models,
                activeModelId = active?.Id
            });
        }

        /// <summary>POST /api/aimodels/select — switch the active model for all subsequent analyses</summary>
        [HttpPost("select")]
        public async Task<IActionResult> SelectModel([FromBody] SetAiModelRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.ModelId))
                return BadRequest(new { success = false, error = "ModelId is required" });

            var result = await _aiService.SetActiveModelAsync(request.ModelId, ct);
            if (result == null)
                return NotFound(new { success = false, error = $"Model '{request.ModelId}' not found or unavailable" });

            _logger.LogInformation("AI model switched to {DisplayName}", result.DisplayName);
            return Ok(new { success = true, data = result });
        }

        /// <summary>GET /api/aimodels/active — currently selected model</summary>
        [HttpGet("active")]
        public IActionResult GetActive()
        {
            var active = _aiService.GetActiveModel();
            return Ok(new { success = true, data = active });
        }

        /// <summary>POST /api/aimodels/test — quick round-trip test of the currently active model</summary>
        [HttpPost("test")]
        public async Task<IActionResult> TestActive(CancellationToken ct)
        {
            var active = _aiService.GetActiveModel();
            if (active == null)
                return Ok(new { success = false, error = "No model selected" });

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var reply = await _aiService.ChatAsync(
                "You are a test assistant.", "Reply with exactly: OK", ct);

            bool ok = !reply.StartsWith("AI summary unavailable", StringComparison.OrdinalIgnoreCase) &&
                      !reply.StartsWith("AI analysis unavailable", StringComparison.OrdinalIgnoreCase);

            return Ok(new
            {
                success = ok,
                model = active.DisplayName,
                reply,
                elapsedMs = sw.ElapsedMilliseconds
            });
        }
    }
}
