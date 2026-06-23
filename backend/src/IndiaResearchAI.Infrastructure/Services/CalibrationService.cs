using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Infrastructure.Services
{
    /// <summary>
    /// Grades completed reports against actual subsequent price movement.
    ///
    /// Methodology (deliberately conservative, documented here so the numbers
    /// shown in the UI can be explained rather than taken on faith):
    ///
    ///  - A checkpoint becomes "due" once GeneratedAt + horizon days has passed.
    ///    It is graded exactly once, using the live price at grading time, and
    ///    the result is frozen — re-running this job never changes a past grade.
    ///
    ///  - "Correct direction" requires the price move to clear a small neutral
    ///    band (±NeutralBandPercent). A Buy that's up 0.3% by day 7 is NOT
    ///    counted as a correct call — that's noise, not signal. The same band
    ///    protects Sell calls from being penalised by trivial upward drift.
    ///
    ///  - Hold calls are graded as Correct only if the price stayed within the
    ///    neutral band (the prediction was "nothing dramatic happens", so a big
    ///    move either direction makes that call Incorrect, not Inconclusive).
    ///
    ///  - "Within predicted range" is a separate, stricter check: did the actual
    ///    % change fall inside [UpsideMin, UpsideMax] as stated in the report.
    ///    A call can be directionally Correct while still missing its own range.
    /// </summary>
    public class CalibrationService : ICalibrationService
    {
        // A move smaller than this (in either direction) is treated as noise,
        // not a real test of the call's direction.
        private const decimal NeutralBandPercent = 2.0m;

        private readonly IReportRepository       _reports;
        private readonly ICalibrationRepository  _calibration;
        private readonly IDataIngestionService   _ingestion;
        private readonly ILogger<CalibrationService> _logger;

        private static readonly CalibrationHorizon[] AllHorizons =
        {
            CalibrationHorizon.Day7, CalibrationHorizon.Day30, CalibrationHorizon.Day90
        };

        public CalibrationService(
            IReportRepository       reports,
            ICalibrationRepository calibration,
            IDataIngestionService  ingestion,
            ILogger<CalibrationService> logger)
        {
            _reports     = reports;
            _calibration = calibration;
            _ingestion   = ingestion;
            _logger      = logger;
        }

        public async Task<int> RunDueChecksAsync(CancellationToken ct = default)
        {
            var allReports = await _reports.GetAllUngatedAsync(ct);
            var completed  = allReports.Where(r => r.IsComplete).ToList();
            var gradedCount = 0;

            foreach (var report in completed)
            {
                foreach (var horizon in AllHorizons)
                {
                    ct.ThrowIfCancellationRequested();

                    var dueAt = report.GeneratedAt.AddDays((int)horizon);
                    if (DateTime.UtcNow < dueAt)
                        continue; // checkpoint hasn't matured yet

                    if (await _calibration.CheckExistsAsync(report.Id, horizon, ct))
                        continue; // already graded — never recompute a frozen checkpoint

                    var check = await GradeAsync(report, horizon, dueAt, ct);
                    if (check != null)
                    {
                        await _calibration.SaveCheckAsync(check, ct);
                        gradedCount++;
                    }
                }
            }

            if (gradedCount > 0)
                _logger.LogInformation("Calibration: graded {Count} newly-due checkpoint(s)", gradedCount);

            return gradedCount;
        }

        private async Task<CalibrationCheck?> GradeAsync(
            StockReport report, CalibrationHorizon horizon, DateTime dueAt, CancellationToken ct)
        {
            var priceAtCall = report.Stock?.CurrentPrice ?? 0m;
            if (priceAtCall <= 0)
            {
                _logger.LogWarning(
                    "Calibration: skipping {Ticker} report {ReportId} — no price recorded at call time",
                    report.Ticker, report.Id);
                return null;
            }

            var liveStock = await _ingestion.GetStockAsync(report.Ticker, ct);
            if (liveStock == null || liveStock.CurrentPrice <= 0)
            {
                _logger.LogWarning(
                    "Calibration: could not fetch live price for {Ticker} — will retry next run", report.Ticker);
                return null; // don't grade on missing data; try again on the next scheduled run
            }

            var priceAtCheck = liveStock.CurrentPrice;
            var actualChange = (priceAtCheck - priceAtCall) / priceAtCall * 100m;

            var direction = GradeDirection(report.Recommendation, actualChange);
            var withinRange = actualChange >= report.UpsideMin && actualChange <= report.UpsideMax;

            return new CalibrationCheck
            {
                ReportId             = report.Id,
                Ticker               = report.Ticker,
                Recommendation       = report.Recommendation,
                Confidence           = report.Confidence,
                Horizon              = horizon,
                ReportGeneratedAt    = report.GeneratedAt,
                CheckDueAt           = dueAt,
                PriceAtCall          = priceAtCall,
                PriceAtCheck         = priceAtCheck,
                ActualChangePercent  = Math.Round(actualChange, 2),
                PredictedUpsideMin   = report.UpsideMin,
                PredictedUpsideMax   = report.UpsideMax,
                DirectionOutcome     = direction,
                WithinPredictedRange = withinRange,
                IsGraded             = true,
                GradedAt             = DateTime.UtcNow
            };
        }

        private static DirectionOutcome GradeDirection(Recommendation rec, decimal actualChangePercent)
        {
            bool movedUp   = actualChangePercent > NeutralBandPercent;
            bool movedDown = actualChangePercent < -NeutralBandPercent;
            bool flat      = !movedUp && !movedDown;

            return rec switch
            {
                Recommendation.Buy  => movedUp   ? DirectionOutcome.Correct
                                      : movedDown ? DirectionOutcome.Incorrect
                                      :             DirectionOutcome.Inconclusive,

                Recommendation.Sell => movedDown ? DirectionOutcome.Correct
                                      : movedUp   ? DirectionOutcome.Incorrect
                                      :             DirectionOutcome.Inconclusive,

                // A Hold call is a bet on "nothing dramatic happens" — a big move
                // either direction makes it Incorrect, not a neutral non-event.
                Recommendation.Hold => flat ? DirectionOutcome.Correct : DirectionOutcome.Incorrect,

                _ => DirectionOutcome.Inconclusive
            };
        }

        public async Task<CalibrationDashboard> GetDashboardAsync(CancellationToken ct = default)
        {
            var allChecks = await _calibration.GetAllChecksAsync(ct);
            var allReports = await _reports.GetAllUngatedAsync(ct);

            var statsByHorizon = AllHorizons
                .Select(h => BuildStats(allChecks.Where(c => c.Horizon == h).ToList(), h, recommendationFilter: null))
                .ToList();

            var statsByRecAndHorizon = new List<CalibrationStats>();
            foreach (var horizon in AllHorizons)
            {
                foreach (var rec in new[] { Recommendation.Buy, Recommendation.Hold, Recommendation.Sell })
                {
                    var subset = allChecks.Where(c => c.Horizon == horizon && c.Recommendation == rec).ToList();
                    statsByRecAndHorizon.Add(BuildStats(subset, horizon, rec.ToString()));
                }
            }

            var pendingCount = CountPendingCheckpoints(allReports, allChecks);

            return new CalibrationDashboard
            {
                StatsByHorizon = statsByHorizon,
                StatsByRecommendationAndHorizon = statsByRecAndHorizon,
                RecentChecks = allChecks.OrderByDescending(c => c.GradedAt).Take(50).ToList(),
                PendingCheckCount = pendingCount,
                TotalReportsTracked = allReports.Count(r => r.IsComplete),
                GeneratedAt = DateTime.UtcNow
            };
        }

        private static int CountPendingCheckpoints(List<StockReport> reports, List<CalibrationCheck> graded)
        {
            int pending = 0;
            foreach (var report in reports.Where(r => r.IsComplete))
            {
                foreach (var horizon in AllHorizons)
                {
                    var dueAt = report.GeneratedAt.AddDays((int)horizon);
                    bool alreadyGraded = graded.Any(c => c.ReportId == report.Id && c.Horizon == horizon);
                    if (!alreadyGraded && dueAt > DateTime.UtcNow)
                        pending++;
                }
            }
            return pending;
        }

        private static CalibrationStats BuildStats(
            List<CalibrationCheck> checks, CalibrationHorizon horizon, string? recommendationFilter)
        {
            return new CalibrationStats
            {
                Horizon              = horizon,
                RecommendationFilter = recommendationFilter,
                TotalGraded          = checks.Count,
                CorrectCount         = checks.Count(c => c.DirectionOutcome == DirectionOutcome.Correct),
                IncorrectCount       = checks.Count(c => c.DirectionOutcome == DirectionOutcome.Incorrect),
                InconclusiveCount    = checks.Count(c => c.DirectionOutcome == DirectionOutcome.Inconclusive),
                WithinRangeCount     = checks.Count(c => c.WithinPredictedRange),
                AverageActualChangePercent = checks.Count > 0
                    ? Math.Round(checks.Average(c => c.ActualChangePercent), 2)
                    : 0m
            };
        }
    }
}
