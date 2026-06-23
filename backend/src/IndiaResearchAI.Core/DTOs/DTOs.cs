namespace IndiaResearchAI.Core.DTOs
{
    public record StockSummaryDto(
        string    Ticker,
        string    Name,
        string    Exchange,
        string    Sector,
        decimal   Price,
        decimal   PriceChangePercent,
        string    Recommendation,
        decimal   ConfidencePercent,
        DateTime? LastReportAt
    );

    public record RunAnalysisRequest(string Ticker);
    public record BatchAnalysisRequest(List<string> Tickers);

    public record StockReportDto
    {
        public string  Id                    { get; init; } = string.Empty;
        public string  Ticker                { get; init; } = string.Empty;
        public string  StockName             { get; init; } = string.Empty;
        public string  Exchange              { get; init; } = string.Empty;
        public string  Sector                { get; init; } = string.Empty;
        public decimal Price                 { get; init; }
        public decimal PriceChangePercent    { get; init; }
        // Issue 1 fix: expose when price was last fetched and its source
        public DateTime PriceLastUpdated     { get; init; }
        public string   PriceSource          { get; init; } = string.Empty;
        public string  Recommendation        { get; init; } = string.Empty;
        public string  Confidence            { get; init; } = string.Empty;
        public decimal ConfidencePercent     { get; init; }
        public decimal UpsideMin             { get; init; }
        public decimal UpsideMax             { get; init; }
        public decimal RiskScore             { get; init; }
        public decimal AllocationPercent     { get; init; }
        public List<string> BullCases             { get; init; } = new();
        public List<string> BearCases             { get; init; } = new();
        public List<string> InvalidationTriggers  { get; init; } = new();
        public string  FinalReasoning        { get; init; } = string.Empty;
        public List<AgentResultDto>  AgentResults { get; init; } = new();
        public ScoringBreakdownDto   Scoring      { get; init; } = new();
        public string  PipelineStage         { get; init; } = string.Empty;
        public DateTime GeneratedAt          { get; init; }
        public bool    IsComplete            { get; init; }
    }

    public record AgentResultDto
    {
        public string  AgentType    { get; init; } = string.Empty;
        public string  DisplayName  { get; init; } = string.Empty;
        public int     Score        { get; init; }
        public string  Summary      { get; init; } = string.Empty;
        public List<string> Bullets { get; init; } = new();
        public bool    IsSuccessful { get; init; }
        public TimeSpan Duration    { get; init; }
    }

    public record ScoringBreakdownDto
    {
        public int     FundamentalScore   { get; init; }
        public int     ValuationScore     { get; init; }
        public int     TechnicalScore     { get; init; }
        public int     NewsSentimentScore { get; init; }
        public int     RiskScore          { get; init; }
        public int     MacroSectorScore   { get; init; }
        public int     BreakoutScore      { get; init; }
        public decimal WeightedTotal      { get; init; }
    }

    public record PipelineStatusDto(
        string RunId,
        string Ticker,
        string Stage,
        List<AgentStatusDto> Agents,
        int    ProgressPercent,
        string? CurrentMessage,
        DateTime StartedAt
    );

    public record AgentStatusDto(
        string AgentType,
        string DisplayName,
        bool   IsRunning,
        bool   IsComplete,
        bool   HasError,
        int?   Score
    );

    public record NewsItemDto(
        string  Id,
        string  Ticker,
        string  Headline,
        string  Summary,
        string  Source,
        string  Sentiment,
        decimal SentimentScore,
        DateTime PublishedAt
    );

    public record TickerSearchResultDto(
        string  Symbol,
        string  Name,
        string? Isin,
        string  Exchange,
        string  QuoteType
    );

    public record BreakoutScanApiRequest(
        List<string>? Tickers,
        int MinSignalScore = 60
    );

    public record BreakoutCandidateDto(
        string  Ticker,
        string  Name,
        string  Sector,
        string  Direction,          // "BullishBreakout" | "BearishBreakdown"
        decimal CurrentPrice,
        decimal DayChangePercent,
        decimal TriggerLevel,
        decimal BreakoutPercent,
        decimal VolumeRatio,
        int     SignalScore,
        decimal Rsi,
        bool    MacdConfirms,
        bool    TrendConfirms,
        List<string> Evidence,
        decimal SuggestedStopLoss,
        decimal SuggestedTarget,
        DateTime ScannedAt
    );

    public record BreakoutScanResultDto(
        List<BreakoutCandidateDto> BullishBreakouts,
        List<BreakoutCandidateDto> BearishBreakdowns,
        int      StocksScanned,
        int      StocksWithNoSignal,
        int      StocksFailed,
        DateTime ScannedAt,
        double   DurationSeconds
    );

    public record CalibrationCheckDto(
        string   Id,
        string   ReportId,
        string   Ticker,
        string   Recommendation,
        string   Confidence,
        int      HorizonDays,
        DateTime ReportGeneratedAt,
        DateTime CheckDueAt,
        decimal  PriceAtCall,
        decimal  PriceAtCheck,
        decimal  ActualChangePercent,
        decimal  PredictedUpsideMin,
        decimal  PredictedUpsideMax,
        string   DirectionOutcome,
        bool     WithinPredictedRange,
        DateTime? GradedAt
    );

    public record CalibrationStatsDto(
        int      HorizonDays,
        string?  RecommendationFilter,
        int      TotalGraded,
        int      CorrectCount,
        int      IncorrectCount,
        int      InconclusiveCount,
        int      WithinRangeCount,
        decimal  AverageActualChangePercent,
        decimal? HitRatePercent
    );

    public record CalibrationDashboardDto(
        List<CalibrationStatsDto> StatsByHorizon,
        List<CalibrationStatsDto> StatsByRecommendationAndHorizon,
        List<CalibrationCheckDto> RecentChecks,
        int      PendingCheckCount,
        int      TotalReportsTracked,
        DateTime GeneratedAt
    );

    public record ApiResponse<T>(bool Success, T? Data, string? Error = null);
}
