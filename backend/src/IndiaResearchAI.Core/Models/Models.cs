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
        public decimal WeightedTotal      { get; set; }

        public decimal ComputeWeighted() =>
            FundamentalScore   * 0.30m +
            ValuationScore     * 0.20m +
            TechnicalScore     * 0.15m +
            NewsSentimentScore * 0.10m +
            (100 - RiskScore)  * 0.20m +
            MacroSectorScore   * 0.05m;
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
}
