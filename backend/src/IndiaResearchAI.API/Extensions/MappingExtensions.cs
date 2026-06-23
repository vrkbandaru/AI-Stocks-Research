using IndiaResearchAI.Core.DTOs;
using IndiaResearchAI.Core.Models;

namespace IndiaResearchAI.API.Extensions
{
    public static class MappingExtensions
    {
        public static StockReportDto ToDto(this StockReport r) => new()
        {
            Id                   = r.Id,
            Ticker               = r.Ticker,
            StockName            = r.Stock?.Name            ?? r.Ticker,
            Exchange             = r.Stock?.Exchange.ToString() ?? "NSE",
            Sector               = r.Stock?.Sector.ToString()   ?? string.Empty,
            Price                = r.Stock?.CurrentPrice        ?? 0m,
            PriceChangePercent   = r.Stock?.PriceChangePercent  ?? 0m,
            PriceLastUpdated     = r.Stock?.LastUpdated         ?? r.GeneratedAt,
            PriceSource          = r.Stock?.PriceSource         ?? string.Empty,
            Recommendation       = r.Recommendation.ToString(),
            Confidence           = r.Confidence.ToString(),
            ConfidencePercent    = r.ConfidencePercent,
            UpsideMin            = r.UpsideMin,
            UpsideMax            = r.UpsideMax,
            RiskScore            = r.RiskScore,
            AllocationPercent    = r.AllocationPercent,
            BullCases            = r.BullCases,
            BearCases            = r.BearCases,
            InvalidationTriggers = r.InvalidationTriggers,
            FinalReasoning       = r.FinalReasoning,
            AgentResults         = r.AgentResults.Select(a => a.ToDto()).ToList(),
            Scoring              = r.Scoring.ToDto(),
            PipelineStage        = r.CurrentStage.ToString(),
            GeneratedAt          = r.GeneratedAt,
            IsComplete           = r.IsComplete
        };

        public static AgentResultDto ToDto(this AgentResult a) => new()
        {
            AgentType    = a.AgentType.ToString(),
            DisplayName  = a.AgentType.ToString(),
            Score        = a.Score,
            Summary      = a.Summary,
            Bullets      = a.Bullets,
            IsSuccessful = a.IsSuccessful,
            Duration     = a.Duration
        };

        public static ScoringBreakdownDto ToDto(this ScoringBreakdown s) => new()
        {
            FundamentalScore     = s.FundamentalScore,
            ValuationScore       = s.ValuationScore,
            TechnicalScore       = s.TechnicalScore,
            NewsSentimentScore   = s.NewsSentimentScore,
            RiskScore            = s.RiskScore,
            MacroSectorScore     = s.MacroSectorScore,
            BreakoutScore        = s.BreakoutScore,
            WeightedTotal        = s.WeightedTotal
        };

        public static PipelineStatusDto ToDto(this PipelineStatus p) => new(
            p.RunId,
            p.Ticker,
            p.Stage.ToString(),
            p.Agents.Select(a => new AgentStatusDto(
                a.AgentType.ToString(),
                a.DisplayName,
                a.IsRunning,
                a.IsComplete,
                a.HasError,
                a.Score)).ToList(),
            p.ProgressPercent,
            p.CurrentMessage,
            p.StartedAt
        );

        public static BreakoutCandidateDto ToDto(this BreakoutCandidate c) => new(
            c.Ticker,
            c.Name,
            c.Sector,
            c.Direction.ToString(),
            c.CurrentPrice,
            c.DayChangePercent,
            c.TriggerLevel,
            c.BreakoutPercent,
            c.VolumeRatio,
            c.SignalScore,
            c.Rsi,
            c.MacdConfirms,
            c.TrendConfirms,
            c.Evidence,
            c.SuggestedStopLoss,
            c.SuggestedTarget,
            c.ScannedAt
        );

        public static BreakoutScanResultDto ToDto(this BreakoutScanResult r) => new(
            r.BullishBreakouts.Select(b => b.ToDto()).ToList(),
            r.BearishBreakdowns.Select(b => b.ToDto()).ToList(),
            r.StocksScanned,
            r.StocksWithNoSignal,
            r.StocksFailed,
            r.ScannedAt,
            Math.Round(r.Duration.TotalSeconds, 1)
        );

        public static CalibrationCheckDto ToDto(this CalibrationCheck c) => new(
            c.Id,
            c.ReportId,
            c.Ticker,
            c.Recommendation.ToString(),
            c.Confidence.ToString(),
            (int)c.Horizon,
            c.ReportGeneratedAt,
            c.CheckDueAt,
            c.PriceAtCall,
            c.PriceAtCheck,
            c.ActualChangePercent,
            c.PredictedUpsideMin,
            c.PredictedUpsideMax,
            c.DirectionOutcome.ToString(),
            c.WithinPredictedRange,
            c.GradedAt
        );

        public static CalibrationStatsDto ToDto(this CalibrationStats s) => new(
            (int)s.Horizon,
            s.RecommendationFilter,
            s.TotalGraded,
            s.CorrectCount,
            s.IncorrectCount,
            s.InconclusiveCount,
            s.WithinRangeCount,
            s.AverageActualChangePercent,
            s.HitRatePercent
        );

        public static CalibrationDashboardDto ToDto(this CalibrationDashboard d) => new(
            d.StatsByHorizon.Select(s => s.ToDto()).ToList(),
            d.StatsByRecommendationAndHorizon.Select(s => s.ToDto()).ToList(),
            d.RecentChecks.Select(c => c.ToDto()).ToList(),
            d.PendingCheckCount,
            d.TotalReportsTracked,
            d.GeneratedAt
        );
    }
}
