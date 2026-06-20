using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Memory
{
    /// <summary>
    /// Agent 10 — Memory Agent
    /// Compares the current analysis against prior reports stored in the repository.
    /// Detects thesis drift — when fundamental assumptions have materially changed.
    /// </summary>
    public class MemoryAgent : BaseAgent
    {
        private readonly IReportRepository _repository;

        public override AgentType AgentType   => AgentType.Memory;
        public override string    DisplayName => "Memory Agent";

        public MemoryAgent(
            IDataIngestionService ds,
            IAzureFoundryService  fs,
            IReportRepository     repository,
            ILogger<MemoryAgent>  l)
            : base(ds, fs, l)
        {
            _repository = repository;
        }

        protected override async Task<AgentResult> RunAnalysisAsync(string ticker, CancellationToken ct)
        {
            ticker = ticker.Trim().ToUpperInvariant().Replace("{","").Replace("}","");

            var priorReports = await _repository.GetByTickerAsync(ticker, ct);
            var bullets      = new List<string>();
            int score        = 70;

            if (!priorReports.Any())
            {
                bullets.Add($"📋 First-time analysis for {ticker} — establishing baseline");
                bullets.Add("Future runs will compare against this report for drift detection");

                return new AgentResult
                {
                    Score   = score,
                    Summary = $"No prior reports found for {ticker}. " +
                               "This is the first analysis. Baseline will be stored after this pipeline completes.",
                    Bullets = bullets,
                    Details = new Dictionary<string, object>
                    {
                        ["prior_report_count"] = 0,
                        ["thesis_drift"]       = false
                    }
                };
            }

            // Most recent completed report
            var latest    = priorReports
                .Where(r => r.IsComplete)
                .OrderByDescending(r => r.GeneratedAt)
                .FirstOrDefault();

            if (latest == null)
            {
                bullets.Add($"📋 {priorReports.Count} prior report(s) found but none completed yet");
                return new AgentResult { Score = score, Summary = "Prior reports found but incomplete.", Bullets = bullets };
            }

            var priorRec   = latest.Recommendation.ToString();
            var priorConf  = latest.ConfidencePercent;
            var priorScore = latest.Scoring.WeightedTotal;
            var daysSince  = (DateTime.UtcNow - latest.GeneratedAt).TotalDays;

            bullets.Add($"📅 Prior report: {latest.GeneratedAt:dd-MMM-yyyy HH:mm} UTC — {priorRec} ({priorConf:F0}% confidence · score {priorScore:F1})");
            bullets.Add($"📊 History depth: {priorReports.Count} report(s) · Days since last: {(int)daysSince}");

            // Drift detection
            var driftSignals = new List<string>();

            if (daysSince > 90)
                driftSignals.Add($"Report is {(int)daysSince} days old — re-analysis recommended");

            if (priorReports.Count >= 2)
            {
                var older = priorReports
                    .Where(r => r.IsComplete && r.Id != latest.Id)
                    .OrderByDescending(r => r.GeneratedAt)
                    .FirstOrDefault();

                if (older != null)
                {
                    double scoreDelta = (double)(priorScore - older.Scoring.WeightedTotal);
                    if (Math.Abs(scoreDelta) > 10)
                        driftSignals.Add($"Score shifted {scoreDelta:+0.0;-0.0} pts since {older.GeneratedAt:MMM-yyyy}");
                    if (latest.Recommendation != older.Recommendation)
                        driftSignals.Add($"Recommendation changed: {older.Recommendation} → {latest.Recommendation}");
                }
            }

            if (driftSignals.Any())
            {
                score = 62;
                driftSignals.ForEach(s => bullets.Add($"⚠ Drift: {s}"));
            }
            else
            {
                score = 78;
                bullets.Add("✓ Thesis stable — no significant drift detected across reports");
            }

            var context = new Dictionary<string, object>
            {
                ["ticker"]        = ticker,
                ["prior_rec"]     = priorRec,
                ["prior_score"]   = priorScore,
                ["days_since"]    = (int)daysSince,
                ["drift_signals"] = driftSignals
            };

            var summary = await FoundryService.AnalyzeWithContextAsync(
                $"In 2 sentences, comment on how the investment thesis for {ticker} has evolved " +
                "based on prior analysis history. Highlight material changes or thesis stability.",
                context, ct);

            return new AgentResult
            {
                Score   = score,
                Summary = summary,
                Bullets = bullets,
                Details = new Dictionary<string, object>
                {
                    ["prior_report_count"] = priorReports.Count,
                    ["thesis_drift"]       = driftSignals.Any(),
                    ["drift_signals"]      = driftSignals,
                    ["last_recommendation"]= priorRec,
                    ["days_since_last"]    = (int)daysSince
                }
            };
        }
    }
}
