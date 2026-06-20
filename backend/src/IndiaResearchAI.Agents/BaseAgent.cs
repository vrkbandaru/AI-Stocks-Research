using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents
{
    public abstract class BaseAgent : IStockAgent
    {
        protected readonly IDataIngestionService DataService;
        protected readonly IAzureFoundryService  FoundryService;
        protected readonly ILogger               Logger;

        public abstract AgentType AgentType   { get; }
        public abstract string    DisplayName { get; }

        protected BaseAgent(
            IDataIngestionService dataService,
            IAzureFoundryService  foundryService,
            ILogger               logger)
        {
            DataService    = dataService;
            FoundryService = foundryService;
            Logger         = logger;
        }

        public async Task<AgentResult> AnalyzeAsync(string ticker, CancellationToken ct = default)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Logger.LogInformation("[{Agent}] Starting analysis for {Ticker}", DisplayName, ticker);
                var result       = await RunAnalysisAsync(ticker, ct);
                result.AgentType   = AgentType;
                result.Ticker      = ticker;
                result.CompletedAt = DateTime.UtcNow;
                result.Duration    = sw.Elapsed;
                result.IsSuccessful = true;
                Logger.LogInformation("[{Agent}] Completed {Ticker} — Score: {Score}", DisplayName, ticker, result.Score);
                return result;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{Agent}] Failed for {Ticker}", DisplayName, ticker);
                return new AgentResult
                {
                    AgentType    = AgentType,
                    Ticker       = ticker,
                    Score        = 0,
                    Summary      = $"Agent error: {ex.Message}",
                    Bullets      = new List<string>(),
                    IsSuccessful = false,
                    ErrorMessage = ex.Message,
                    CompletedAt  = DateTime.UtcNow,
                    Duration     = sw.Elapsed
                };
            }
        }

        protected abstract Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct);

        /// <summary>Clamps an integer score to [min, max]. Accessible to all derived agents.</summary>
        protected static int Clamp(int value, int min = 0, int max = 100) =>
            Math.Max(min, Math.Min(max, value));
    }
}
