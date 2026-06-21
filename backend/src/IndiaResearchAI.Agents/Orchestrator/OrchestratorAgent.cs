using IndiaResearchAI.Agents.BreakoutScanner;
using IndiaResearchAI.Agents.CorporateActions;
using IndiaResearchAI.Agents.Critic;
using IndiaResearchAI.Agents.DataIngestion;
using IndiaResearchAI.Agents.DataValidation;
using IndiaResearchAI.Agents.Fundamental;
using IndiaResearchAI.Agents.MacroSector;
using IndiaResearchAI.Agents.Memory;
using IndiaResearchAI.Agents.NewsSentiment;
using IndiaResearchAI.Agents.Portfolio;
using IndiaResearchAI.Agents.Risk;
using IndiaResearchAI.Agents.Technical;
using IndiaResearchAI.Agents.Valuation;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Agents.Orchestrator
{
    /// <summary>
    /// Orchestrates the full 13-agent pipeline:
    ///  1  DataIngestionAgent     — fetch all raw data
    ///  2  DataValidationAgent    — validate quality, block on failure
    ///  3  FundamentalAgent       — business quality, growth, margins
    ///  4  ValuationAgent         — fair value, DCF, multiples
    ///  5  TechnicalAgent         — trend, momentum, support/resistance
    ///  6  NewsSentimentAgent     — event risk, earnings tone
    ///  7  RiskAgent              — leverage, liquidity, downside
    ///  8  MacroSectorAgent       — India policy, sector cycle
    ///  9  CorporateActionsAgent  — dividends, splits, pledges
    /// 10  MemoryAgent            — thesis history, drift detection
    /// 11  BreakoutContextAgent   — live breakout/breakdown timing signal
    /// 12  CriticAgent            — challenges assumptions (debate)
    /// 13  PortfolioAgent         — final verdict, allocation
    /// </summary>
    public class OrchestratorAgent : IOrchestratorAgent
    {
        private readonly DataIngestionAgent    _ingestion;
        private readonly DataValidationAgent   _validation;
        private readonly FundamentalAgent      _fundamental;
        private readonly ValuationAgent        _valuation;
        private readonly TechnicalAgent        _technical;
        private readonly NewsSentimentAgent    _newsSentiment;
        private readonly RiskAgent             _risk;
        private readonly MacroSectorAgent      _macro;
        private readonly CorporateActionsAgent _corporateActions;
        private readonly MemoryAgent           _memory;
        private readonly BreakoutContextAgent  _breakoutContext;
        private readonly CriticAgent           _critic;
        private readonly PortfolioAgent        _portfolio;
        private readonly IDataIngestionService _dataService;
        private readonly IReportRepository     _reportRepo;
        private readonly ILogger<OrchestratorAgent> _logger;

        public OrchestratorAgent(
            DataIngestionAgent    ingestion,
            DataValidationAgent   validation,
            FundamentalAgent      fundamental,
            ValuationAgent        valuation,
            TechnicalAgent        technical,
            NewsSentimentAgent    newsSentiment,
            RiskAgent             risk,
            MacroSectorAgent      macro,
            CorporateActionsAgent corporateActions,
            MemoryAgent           memory,
            BreakoutContextAgent  breakoutContext,
            CriticAgent           critic,
            PortfolioAgent        portfolio,
            IDataIngestionService dataService,
            IReportRepository     reportRepo,
            ILogger<OrchestratorAgent> logger)
        {
            _ingestion        = ingestion;
            _validation       = validation;
            _fundamental      = fundamental;
            _valuation        = valuation;
            _technical        = technical;
            _newsSentiment    = newsSentiment;
            _risk             = risk;
            _macro            = macro;
            _corporateActions = corporateActions;
            _memory           = memory;
            _breakoutContext  = breakoutContext;
            _critic           = critic;
            _portfolio        = portfolio;
            _dataService      = dataService;
            _reportRepo       = reportRepo;
            _logger           = logger;
        }

        public async Task<StockReport> RunPipelineAsync(
            string ticker,
            IProgress<PipelineStatus>? progress = null,
            CancellationToken ct = default)
        {
            var runId     = Guid.NewGuid().ToString("N")[..8];
            var startedAt = DateTime.UtcNow;
            var report    = new StockReport { Ticker = ticker, GeneratedAt = startedAt };

            void Emit(PipelineStage stage, string message, int pct, List<AgentStatus>? agents = null) =>
                progress?.Report(new PipelineStatus
                {
                    RunId           = runId,
                    Ticker          = ticker,
                    Stage           = stage,
                    Agents          = agents ?? new(),
                    ProgressPercent = pct,
                    CurrentMessage  = message,
                    StartedAt       = startedAt
                });

            _logger.LogInformation("[{RunId}] Pipeline started for {Ticker}", runId, ticker);

            // ── Stage 1: Data Ingestion ───────────────────────────────────────
            Emit(PipelineStage.DataCollection, "Agent 1: Fetching live data from NSE/BSE…", 8);
            var ingestionResult = await _ingestion.AnalyzeAsync(ticker, ct);
            report.AgentResults.Add(ingestionResult);

            // ── Stage 2: Data Validation ─────────────────────────────────────
            Emit(PipelineStage.Validation, "Agent 2: Validating data quality…", 15);
            var validationResult = await _validation.AnalyzeAsync(ticker, ct);
            report.AgentResults.Add(validationResult);

            // Block pipeline if data quality is critically low
            if (validationResult.Score < 30)
            {
                report.FinalReasoning = $"Pipeline blocked: data validation failed for {ticker}. " +
                                        $"Score: {validationResult.Score}/100. " +
                                        $"Errors: {string.Join("; ", validationResult.Details.GetValueOrDefault("errors") as List<string> ?? new())}";
                report.CurrentStage   = PipelineStage.Validation;
                report.Stock          = await _dataService.GetStockAsync(ticker, ct) ?? new Stock { Ticker = ticker };
                await _reportRepo.SaveAsync(report, ct);
                _logger.LogWarning("[{RunId}] Pipeline blocked for {Ticker} — validation score {Score}", runId, ticker, validationResult.Score);
                return report;
            }

            // ── Stage 3: Parallel analysis (9 agents) ────────────────────────
            Emit(PipelineStage.ParallelAnalysis, "Agents 3–11: Running 9 specialist agents in parallel…", 25,
                MakeStatuses(new[] { AgentType.Fundamental, AgentType.Valuation, AgentType.Technical,
                    AgentType.NewsSentiment, AgentType.Risk, AgentType.MacroSector,
                    AgentType.CorporateActions, AgentType.Memory, AgentType.BreakoutScanner }, running: true));

            var parallelResults = await Task.WhenAll(
                _fundamental.AnalyzeAsync(ticker, ct),
                _valuation.AnalyzeAsync(ticker, ct),
                _technical.AnalyzeAsync(ticker, ct),
                _newsSentiment.AnalyzeAsync(ticker, ct),
                _risk.AnalyzeAsync(ticker, ct),
                _macro.AnalyzeAsync(ticker, ct),
                _corporateActions.AnalyzeAsync(ticker, ct),
                _memory.AnalyzeAsync(ticker, ct),
                _breakoutContext.AnalyzeAsync(ticker, ct)
            );

            report.AgentResults.AddRange(parallelResults);

            Emit(PipelineStage.ParallelAnalysis, "Parallel analysis complete.", 60,
                MakeStatuses(parallelResults.Select(r => r.AgentType).ToArray(), results: parallelResults));

            // ── Stage 4: Debate ───────────────────────────────────────────────
            Emit(PipelineStage.Debate, "Agent 12: Critic reviewing all agent assumptions…", 72);
            var criticResult = await _critic.CritiqueAsync(ticker, parallelResults.ToList(), ct);
            report.AgentResults.Add(criticResult);

            // ── Stage 5: Evidence merge ───────────────────────────────────────
            Emit(PipelineStage.EvidenceMerge, "Merging evidence, computing weighted score…", 82);
            var scoring = BuildScoring(parallelResults);
            scoring.WeightedTotal = scoring.ComputeWeighted();
            report.Scoring = scoring;

            // ── Stage 6: Final recommendation ────────────────────────────────
            Emit(PipelineStage.Recommendation, "Agent 13: Portfolio agent producing final verdict…", 92);
            var rec = await _portfolio.ProduceFinalRecommendationAsync(
                ticker, scoring, parallelResults.ToList(), ct);

            report.Recommendation       = rec.Recommendation;
            report.Confidence           = rec.Confidence;
            report.ConfidencePercent    = rec.ConfidencePercent;
            report.UpsideMin            = rec.UpsideMin;
            report.UpsideMax            = rec.UpsideMax;
            report.RiskScore            = rec.RiskScore;
            report.AllocationPercent    = rec.AllocationPercent;
            report.BullCases            = rec.BullCases;
            report.BearCases            = rec.BearCases;
            report.InvalidationTriggers = rec.InvalidationTriggers;
            report.FinalReasoning       = rec.FinalReasoning;
            report.Stock                = await _dataService.GetStockAsync(ticker, ct)
                                          ?? new Stock { Ticker = ticker };
            report.CurrentStage         = PipelineStage.Complete;
            report.IsComplete           = true;

            await _reportRepo.SaveAsync(report, ct);

            Emit(PipelineStage.Complete, $"Analysis complete — {rec.Recommendation} ({rec.ConfidencePercent:F0}% confidence)", 100);
            _logger.LogInformation("[{RunId}] Complete for {Ticker} — {Rec} ({Conf:F0}%)",
                runId, ticker, rec.Recommendation, rec.ConfidencePercent);

            return report;
        }

        public async Task<List<StockReport>> RunBatchAsync(List<string> tickers, CancellationToken ct = default)
        {
            var reports = new List<StockReport>();
            foreach (var ticker in tickers)
            {
                try   { reports.Add(await RunPipelineAsync(ticker, null, ct)); }
                catch (Exception ex) { _logger.LogError(ex, "Batch failed for {Ticker}", ticker); }
            }
            return reports;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static ScoringBreakdown BuildScoring(AgentResult[] results)
        {
            int Get(AgentType t) => results.FirstOrDefault(r => r.AgentType == t)?.Score ?? 50;
            return new ScoringBreakdown
            {
                FundamentalScore   = Get(AgentType.Fundamental),
                ValuationScore     = Get(AgentType.Valuation),
                TechnicalScore     = Get(AgentType.Technical),
                NewsSentimentScore = Get(AgentType.NewsSentiment),
                RiskScore          = Get(AgentType.Risk),
                MacroSectorScore   = Get(AgentType.MacroSector),
                BreakoutScore      = Get(AgentType.BreakoutScanner)
            };
        }

        private static List<AgentStatus> MakeStatuses(
            AgentType[] types,
            bool running = false,
            AgentResult[]? results = null)
        {
            return types.Select(t =>
            {
                var r = results?.FirstOrDefault(x => x.AgentType == t);
                return new AgentStatus
                {
                    AgentType   = t,
                    DisplayName = t.ToString(),
                    IsRunning   = running && r == null,
                    IsComplete  = r != null,
                    HasError    = r != null && !r.IsSuccessful,
                    Score       = r?.Score
                };
            }).ToList();
        }
    }
}
