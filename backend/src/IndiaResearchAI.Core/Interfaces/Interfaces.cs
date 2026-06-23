using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Models;

namespace IndiaResearchAI.Core.Interfaces
{
    public interface IStockAgent
    {
        AgentType AgentType   { get; }
        string    DisplayName { get; }
        Task<AgentResult> AnalyzeAsync(string ticker, CancellationToken ct = default);
    }

    public interface IOrchestratorAgent
    {
        Task<StockReport>       RunPipelineAsync(string ticker, IProgress<PipelineStatus>? progress = null, CancellationToken ct = default);
        Task<List<StockReport>> RunBatchAsync(List<string> tickers, CancellationToken ct = default);
    }

    /// <summary>
    /// Agent 13: Breakout Scanner. Operates across a universe of stocks rather
    /// than a single ticker — screens for technical breakout (bullish) and
    /// breakdown (bearish) setups confirmed by volume, trend, and momentum.
    /// </summary>
    public interface IBreakoutScannerAgent
    {
        Task<BreakoutScanResult> ScanAsync(
            List<string>? tickers = null,
            int minSignalScore = 60,
            IProgress<(int done, int total)>? progress = null,
            CancellationToken ct = default);

        /// <summary>
        /// Runs the same breakout/breakdown check used by the universe scanner,
        /// but for a single ticker. Lets the per-stock research pipeline reuse
        /// the exact same trigger logic without duplicating it or running a
        /// full universe scan just to check one stock.
        /// </summary>
        Task<TickerScanResult> EvaluateTickerAsync(string ticker, CancellationToken ct = default);
    }

    public interface IDataIngestionService
    {
        Task<Stock?>         GetStockAsync(string ticker, CancellationToken ct = default);
        Task<FinancialData?> GetFinancialsAsync(string ticker, CancellationToken ct = default);
        Task<TechnicalData?> GetTechnicalsAsync(string ticker, CancellationToken ct = default);
        Task<List<NewsItem>> GetNewsAsync(string ticker, int days = 30, CancellationToken ct = default);
        Task<List<string>>   GetUniverseAsync(CancellationToken ct = default);
        /// <summary>
        /// Broader universe used by the breakout scanner — larger than the curated
        /// watchlist so screening surfaces signals across more sectors. Still a
        /// representative liquid universe, not literally every NSE/BSE listing.
        /// </summary>
        Task<List<string>>   GetScanUniverseAsync(CancellationToken ct = default);
        Task<(string crumb, string cookie)> GetYahooCrumbAsync(CancellationToken ct = default);
        /// <summary>Searches Yahoo Finance for a ticker/company name/ISIN match. Used by the Angular search box.</summary>
        Task<List<TickerSearchResult>> SearchTickersAsync(string query, CancellationToken ct = default);
    }

    public interface IDataValidationService
    {
        Task<ValidationResult> ValidateAsync(string ticker, CancellationToken ct = default);
    }

    public interface IReportRepository
    {
        Task SaveAsync(StockReport report, CancellationToken ct = default);
        Task<StockReport?>       GetByIdAsync(string id, CancellationToken ct = default);
        Task<StockReport?>       GetLatestAsync(string ticker, CancellationToken ct = default);
        Task<List<StockReport>>  GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default);
        Task<List<StockReport>>  GetByTickerAsync(string ticker, CancellationToken ct = default);
        /// <summary>Every stored report, unpaginated — needed by the calibration job to find what's due for grading.</summary>
        Task<List<StockReport>>  GetAllUngatedAsync(CancellationToken ct = default);
    }

    public interface ICalibrationRepository
    {
        Task SaveCheckAsync(CalibrationCheck check, CancellationToken ct = default);
        Task<List<CalibrationCheck>> GetAllChecksAsync(CancellationToken ct = default);
        Task<List<CalibrationCheck>> GetChecksByReportIdAsync(string reportId, CancellationToken ct = default);
        Task<bool> CheckExistsAsync(string reportId, CalibrationHorizon horizon, CancellationToken ct = default);
    }

    /// <summary>
    /// Grades completed reports against actual subsequent price movement at
    /// 7/30/90-day checkpoints, and aggregates the historical hit rate.
    /// This is the "did our past calls turn out to be right" tracker.
    /// </summary>
    public interface ICalibrationService
    {
        /// <summary>
        /// Scans all completed reports, creates any checkpoints that have newly
        /// come due (i.e. enough time has elapsed since GeneratedAt), grades them
        /// against the live price, and stores the result. Safe to call repeatedly —
        /// already-graded checkpoints are never recomputed or overwritten.
        /// </summary>
        Task<int> RunDueChecksAsync(CancellationToken ct = default);

        Task<CalibrationDashboard> GetDashboardAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// A single AI backend (Azure AI Foundry, Ollama, ...) capable of chat completion.
    /// Each provider implements this once; the registry decides which to call.
    /// </summary>
    public interface IAiCompletionProvider
    {
        AiProviderType ProviderType { get; }
        Task<string> ChatAsync(string modelName, string systemPrompt, string userMessage, CancellationToken ct = default);
        /// <summary>Lightweight reachability probe used by diagnostics and the model dropdown.</summary>
        Task<bool> IsAvailableAsync(CancellationToken ct = default);
        /// <summary>Lists model/deployment names this provider currently exposes (e.g. Ollama installed models).</summary>
        Task<List<string>> ListModelsAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Central place the pipeline calls into for AI text generation.
    /// Routes to whichever provider/model is currently selected (UI dropdown or config default).
    /// </summary>
    public interface IAiCompletionService
    {
        Task<string> ChatAsync(string systemPrompt, string userMessage, CancellationToken ct = default);
        Task<string> AnalyzeWithContextAsync(string prompt, Dictionary<string, object> context, CancellationToken ct = default);

        /// <summary>All models across all providers, with live availability flags — powers the dropdown.</summary>
        Task<List<AiModelOption>> GetAvailableModelsAsync(CancellationToken ct = default);

        /// <summary>Switches the active model for all subsequent pipeline runs (process-wide).</summary>
        Task<AiModelOption?> SetActiveModelAsync(string modelId, CancellationToken ct = default);

        AiModelOption? GetActiveModel();
    }

    /// <summary>Deprecated alias kept so older agent code referencing IAzureFoundryService still compiles.</summary>
    public interface IAzureFoundryService : IAiCompletionService { }

    public interface ICacheService
    {
        Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
        Task     SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default);
        Task     RemoveAsync(string key, CancellationToken ct = default);
    }
}
