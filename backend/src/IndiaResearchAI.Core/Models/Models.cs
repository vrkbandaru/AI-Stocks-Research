using IndiaResearchAI.Core.Enums;

namespace IndiaResearchAI.Core.Models
{
    public class Stock
    {
        public string   Ticker               { get; set; } = string.Empty;
        public string   Name                 { get; set; } = string.Empty;
        public Exchange Exchange             { get; set; }
        public Sector   Sector              { get; set; }
        public decimal  CurrentPrice         { get; set; }
        public decimal  PriceChangePercent   { get; set; }
        public decimal  MarketCap            { get; set; }
        public decimal  AverageDailyVolume   { get; set; }
        public bool     IsActive             { get; set; } = true;
        /// <summary>When the price was last fetched. Shown in UI next to price.</summary>
        public DateTime LastUpdated          { get; set; }
        /// <summary>Note shown in UI — e.g. "Mock data" or "Live NSE feed"</summary>
        public string   PriceSource          { get; set; } = "Mock data — update DataIngestionService for live prices";
    }

    public class FinancialData
    {
        public string  Ticker            { get; set; } = string.Empty;
        public string  Quarter           { get; set; } = string.Empty;
        public decimal Revenue           { get; set; }
        public decimal RevenueGrowthYoY  { get; set; }
        public decimal EbitdaMargin      { get; set; }
        public decimal NetMargin         { get; set; }
        public decimal Roe               { get; set; }
        public decimal Roce              { get; set; }
        public decimal DebtToEquity      { get; set; }
        public decimal FreeCashFlow      { get; set; }
        public decimal OrderBook         { get; set; }
        public decimal Pe                { get; set; }
        public decimal Pb                { get; set; }
        public decimal Eps               { get; set; }
        public decimal DcfFairValue      { get; set; }
        public DateTime ReportDate       { get; set; }
    }

    public class TechnicalData
    {
        public string  Ticker            { get; set; } = string.Empty;
        public decimal Rsi               { get; set; }
        public decimal Macd              { get; set; }
        public decimal MacdSignal        { get; set; }
        public decimal Sma50             { get; set; }
        public decimal Sma200            { get; set; }
        public decimal Support           { get; set; }
        public decimal Resistance        { get; set; }
        public decimal AverageVolume20d  { get; set; }
        public bool    AboveSma50        { get; set; }
        public bool    AboveSma200       { get; set; }
        public bool    MacdBullish       { get; set; }
        public DateTime AsOf             { get; set; }

        // ── Breakout-scanner fields ──────────────────────────────────────────
        /// <summary>Latest close, used to test against Support/Resistance for breakout detection.</summary>
        public decimal LastClose         { get; set; }
        /// <summary>Most recent day's traded volume (shares), used vs AverageVolume20d for confirmation.</summary>
        public long    LastVolume        { get; set; }
        /// <summary>Highest close over the prior 52 weeks (or available history if shorter).</summary>
        public decimal High52Week        { get; set; }
        /// <summary>Lowest close over the prior 52 weeks (or available history if shorter).</summary>
        public decimal Low52Week         { get; set; }
        /// <summary>1-day price change %, used to gauge breakout strength.</summary>
        public decimal DayChangePercent  { get; set; }
    }

    public class NewsItem
    {
        public string         Id             { get; set; } = Guid.NewGuid().ToString();
        public string         Ticker         { get; set; } = string.Empty;
        public string         Headline       { get; set; } = string.Empty;
        public string         Summary        { get; set; } = string.Empty;
        public string         Source         { get; set; } = string.Empty;
        public SentimentLabel Sentiment      { get; set; }
        public decimal        SentimentScore { get; set; }
        public DateTime       PublishedAt    { get; set; }
    }

    public class AgentResult
    {
        public AgentType  AgentType    { get; set; }
        public string     Ticker       { get; set; } = string.Empty;
        public int        Score        { get; set; }
        public string     Summary      { get; set; } = string.Empty;
        public List<string> Bullets    { get; set; } = new();
        public Dictionary<string, object> Details { get; set; } = new();
        public bool       IsSuccessful { get; set; }
        public string?    ErrorMessage { get; set; }
        public DateTime   CompletedAt  { get; set; }
        public TimeSpan   Duration     { get; set; }
    }

    public class StockReport
    {
        public string     Id                    { get; set; } = Guid.NewGuid().ToString();
        public string     Ticker                { get; set; } = string.Empty;
        public Stock      Stock                 { get; set; } = new();
        public Recommendation  Recommendation   { get; set; }
        public ConfidenceLevel Confidence        { get; set; }
        public decimal    ConfidencePercent      { get; set; }
        public decimal    UpsideMin              { get; set; }
        public decimal    UpsideMax              { get; set; }
        public decimal    RiskScore              { get; set; }
        public decimal    AllocationPercent      { get; set; }
        public List<string> BullCases            { get; set; } = new();
        public List<string> BearCases            { get; set; } = new();
        public List<string> InvalidationTriggers { get; set; } = new();
        public string     FinalReasoning         { get; set; } = string.Empty;
        public List<AgentResult> AgentResults    { get; set; } = new();
        public ScoringBreakdown  Scoring         { get; set; } = new();
        public PipelineStage CurrentStage        { get; set; }
        public DateTime   GeneratedAt            { get; set; }
        public bool       IsComplete             { get; set; }
    }

    public class ScoringBreakdown
    {
        public int     FundamentalScore   { get; set; }
        public int     ValuationScore     { get; set; }
        public int     TechnicalScore     { get; set; }
        public int     NewsSentimentScore { get; set; }
        public int     RiskScore          { get; set; }
        public int     MacroSectorScore   { get; set; }
        /// <summary>
        /// Live breakout/breakdown timing signal for this specific stock (Agent 13).
        /// 50 = no current trigger (the normal case). Above 50 = live bullish
        /// breakout; below 50 = live bearish breakdown. Intentionally a small
        /// weight — this is a timing overlay, not part of the core thesis.
        /// </summary>
        public int     BreakoutScore      { get; set; } = 50;
        public decimal WeightedTotal      { get; set; }

        public decimal ComputeWeighted() =>
            FundamentalScore   * 0.30m +
            ValuationScore     * 0.20m +
            TechnicalScore     * 0.10m +
            NewsSentimentScore * 0.10m +
            (100 - RiskScore)  * 0.20m +
            MacroSectorScore   * 0.05m +
            BreakoutScore       * 0.05m;
    }

    public class PipelineStatus
    {
        public string     RunId            { get; set; } = string.Empty;
        public string     Ticker           { get; set; } = string.Empty;
        public PipelineStage Stage         { get; set; }
        public List<AgentStatus> Agents    { get; set; } = new();
        public int        ProgressPercent  { get; set; }
        public string?    CurrentMessage   { get; set; }
        public DateTime   StartedAt        { get; set; }
    }

    public class AgentStatus
    {
        public AgentType AgentType    { get; set; }
        public string    DisplayName  { get; set; } = string.Empty;
        public bool      IsRunning    { get; set; }
        public bool      IsComplete   { get; set; }
        public bool      HasError     { get; set; }
        public int?      Score        { get; set; }
    }

    public class ValidationResult
    {
        public string     Ticker            { get; set; } = string.Empty;
        public bool       IsValid           { get; set; }
        public int        DataQualityScore  { get; set; }
        public List<string> Warnings        { get; set; } = new();
        public List<string> Errors          { get; set; } = new();
        public DateTime   ValidatedAt       { get; set; }
    }

    /// <summary>One configured, selectable AI model — shown in the UI dropdown.</summary>
    public class AiModelOption
    {
        public string             Id           { get; set; } = string.Empty; // unique key, e.g. "azure-gpt4o-mini"
        public Enums.AiProviderType Provider   { get; set; }
        public string             DisplayName  { get; set; } = string.Empty; // shown in dropdown, e.g. "Azure · GPT-4o mini"
        public string             ModelName    { get; set; } = string.Empty; // actual model/deployment name sent to API
        public bool               IsAvailable  { get; set; } = true;         // false if provider unreachable
        public bool               IsDefault    { get; set; } = false;
        public string?            UnavailableReason { get; set; }
    }

    /// <summary>Request to change which AI model the pipeline uses for the next run.</summary>
    public class SetAiModelRequest
    {
        public string ModelId { get; set; } = string.Empty;
    }
}

namespace IndiaResearchAI.Core.Models
{
    /// <summary>A single match returned by ticker/company-name/ISIN search.</summary>
    public class TickerSearchResult
    {
        public string  Symbol     { get; set; } = string.Empty; // bare ticker e.g. "PARADEEP"
        public string  Name       { get; set; } = string.Empty; // "Paradeep Phosphates Limited"
        public string? Isin       { get; set; }                  // "INE088F01024" if known
        public string  Exchange   { get; set; } = string.Empty; // "NSI" / "BSE" (Yahoo's codes)
        public string  QuoteType  { get; set; } = string.Empty; // "EQUITY"
    }

    /// <summary>Which side of a breakout was detected.</summary>
    public enum BreakoutDirection
    {
        /// <summary>Bullish breakout — price clears resistance with volume. Long setup.</summary>
        BullishBreakout,
        /// <summary>Bearish breakdown — price breaks below support with volume. Short / exit setup.</summary>
        BearishBreakdown
    }

    /// <summary>
    /// Why a given ticker did or didn't produce a breakout candidate. Used to keep
    /// "no signal today" (the normal, expected outcome for most stocks) clearly
    /// separate from "we genuinely couldn't fetch data for this ticker" — these
    /// were previously conflated, which made every quiet scan look like a system failure.
    /// </summary>
    public enum TickerScanOutcome
    {
        /// <summary>Found a qualifying breakout/breakdown candidate.</summary>
        Candidate,
        /// <summary>Data fetched fine; the stock simply isn't breaking out right now (the normal case).</summary>
        NoSignal,
        /// <summary>Price/technical data could not be fetched for this ticker — a genuine failure.</summary>
        FetchFailed
    }

    /// <summary>
    /// Wraps the outcome of scanning a single ticker, so the caller can tally
    /// real failures separately from the (very common) "no breakout right now" case.
    /// </summary>
    public class TickerScanResult
    {
        public TickerScanOutcome     Outcome   { get; set; }
        public BreakoutCandidate?    Candidate { get; set; }
    }

    /// <summary>
    /// One screened stock that triggered a technical breakout or breakdown signal.
    /// Purely a technical pattern match — not a fundamental recommendation, and not
    /// a guarantee of future performance. Always shown alongside its confirming evidence
    /// so the strength of the signal is visible, not just a bare Buy/Sell label.
    /// </summary>
    public class BreakoutCandidate
    {
        public string            Ticker             { get; set; } = string.Empty;
        public string            Name               { get; set; } = string.Empty;
        public string            Sector             { get; set; } = string.Empty;
        public BreakoutDirection Direction          { get; set; }
        public decimal           CurrentPrice       { get; set; }
        public decimal           DayChangePercent   { get; set; }
        public decimal           TriggerLevel       { get; set; }  // the support/resistance level that was breached
        public decimal           BreakoutPercent    { get; set; }  // % beyond the trigger level
        public decimal           VolumeRatio        { get; set; }  // last volume ÷ 20-day average volume
        public int               SignalScore        { get; set; }  // 0-100 composite strength of this specific signal
        public decimal           Rsi                { get; set; }
        public bool              MacdConfirms       { get; set; }  // MACD direction agrees with the breakout direction
        public bool              TrendConfirms      { get; set; }  // price vs SMA50/SMA200 agrees with the breakout direction
        public List<string>      Evidence           { get; set; } = new(); // human-readable confirming/contradicting factors
        public decimal           SuggestedStopLoss  { get; set; }
        public decimal           SuggestedTarget    { get; set; }  // simple measured-move projection, not a guarantee
        public DateTime          ScannedAt          { get; set; }
    }

    public class BreakoutScanRequest
    {
        /// <summary>Tickers to scan. If empty, scans the default universe.</summary>
        public List<string>? Tickers { get; set; }
        /// <summary>Minimum composite SignalScore (0-100) to include in results. Default 60.</summary>
        public int MinSignalScore { get; set; } = 60;
    }

    public class BreakoutScanResult
    {
        public List<BreakoutCandidate> BullishBreakouts  { get; set; } = new();
        public List<BreakoutCandidate> BearishBreakdowns { get; set; } = new();
        public int                     StocksScanned     { get; set; }
        /// <summary>Data fetched fine, but no breakout/breakdown triggered — the normal, expected case.</summary>
        public int                     StocksWithNoSignal{ get; set; }
        /// <summary>Genuine fetch failures only (e.g. ticker not found, Yahoo Finance unreachable).</summary>
        public int                     StocksFailed      { get; set; }
        public DateTime                ScannedAt         { get; set; }
        public TimeSpan                Duration          { get; set; }
    }

    // ── Calibration / Backtesting ──────────────────────────────────────────────

    /// <summary>The three checkpoints every completed report is graded against.</summary>
    public enum CalibrationHorizon
    {
        Day7  = 7,
        Day30 = 30,
        Day90 = 90
    }

    /// <summary>
    /// Whether the report's direction call (Buy/Hold/Sell) matched what the
    /// price actually did by this checkpoint. Computed once, then frozen —
    /// a past checkpoint is a historical fact and is never recalculated.
    /// </summary>
    public enum DirectionOutcome
    {
        /// <summary>Buy + price rose, or Sell + price fell, beyond a small neutral band.</summary>
        Correct,
        /// <summary>Buy + price fell, or Sell + price rose — the call was wrong.</summary>
        Incorrect,
        /// <summary>Hold + price stayed roughly flat, OR any call where price moved
        /// only marginally (inside the neutral band) — direction wasn't really tested.</summary>
        Inconclusive
    }

    /// <summary>
    /// One graded checkpoint for one report. A Buy report due for grading at
    /// 7/30/90 days produces up to 3 of these as each window matures.
    /// </summary>
    public class CalibrationCheck
    {
        public string             Id               { get; set; } = Guid.NewGuid().ToString();
        public string             ReportId         { get; set; } = string.Empty;
        public string             Ticker           { get; set; } = string.Empty;
        public Recommendation     Recommendation   { get; set; }
        public ConfidenceLevel    Confidence       { get; set; }
        public CalibrationHorizon Horizon          { get; set; }
        public DateTime           ReportGeneratedAt{ get; set; }
        public DateTime           CheckDueAt       { get; set; }
        public decimal            PriceAtCall      { get; set; }
        public decimal            PriceAtCheck     { get; set; }
        public decimal            ActualChangePercent { get; set; }
        /// <summary>The report's own predicted range, for the "within range" check.</summary>
        public decimal            PredictedUpsideMin { get; set; }
        public decimal            PredictedUpsideMax { get; set; }
        public DirectionOutcome   DirectionOutcome { get; set; }
        public bool               WithinPredictedRange { get; set; }
        /// <summary>True once this checkpoint's window has elapsed and it has been graded.</summary>
        public bool               IsGraded         { get; set; }
        public DateTime?          GradedAt         { get; set; }
    }

    /// <summary>Aggregate hit-rate stats for one horizon, optionally filtered by recommendation.</summary>
    public class CalibrationStats
    {
        public CalibrationHorizon Horizon          { get; set; }
        public string?            RecommendationFilter { get; set; } // null = all
        public int                TotalGraded      { get; set; }
        public int                CorrectCount     { get; set; }
        public int                IncorrectCount   { get; set; }
        public int                InconclusiveCount{ get; set; }
        public int                WithinRangeCount { get; set; }
        public decimal            AverageActualChangePercent { get; set; }

        /// <summary>
        /// Directional hit rate, excluding inconclusive calls from the denominator
        /// (an inconclusive Hold isn't a "miss" — it's a call that wasn't really tested).
        /// Returns null when there's no decisive sample yet, so the UI can show
        /// "not enough data" instead of a misleading 0% or 100%.
        /// </summary>
        public decimal? HitRatePercent =>
            (CorrectCount + IncorrectCount) > 0
                ? Math.Round((decimal)CorrectCount / (CorrectCount + IncorrectCount) * 100m, 1)
                : null;
    }

    /// <summary>Full calibration dashboard payload — stats across all three horizons plus recent checks.</summary>
    public class CalibrationDashboard
    {
        public List<CalibrationStats> StatsByHorizon { get; set; } = new();
        public List<CalibrationStats> StatsByRecommendationAndHorizon { get; set; } = new();
        public List<CalibrationCheck> RecentChecks   { get; set; } = new();
        public int                    PendingCheckCount { get; set; } // graded-eligible but not yet due
        public int                    TotalReportsTracked { get; set; }
        public DateTime               GeneratedAt    { get; set; }
    }
}
