export interface StockSummary {
  ticker: string;
  name: string;
  exchange: string;
  sector: string;
  price: number;
  priceChangePercent: number;
  recommendation: string;
  confidencePercent: number;
  lastReportAt?: string;
}

export interface StockReport {
  id: string;
  ticker: string;
  stockName: string;
  exchange: string;
  sector: string;
  price: number;
  priceChangePercent: number;
  priceLastUpdated: string;   // NEW: timestamp of the price
  priceSource: string;         // NEW: "Mock data" or "Live NSE feed"
  recommendation: 'Buy' | 'Hold' | 'Sell';
  confidence: string;
  confidencePercent: number;
  upsideMin: number;
  upsideMax: number;
  riskScore: number;
  allocationPercent: number;
  bullCases: string[];
  bearCases: string[];
  invalidationTriggers: string[];
  finalReasoning: string;
  agentResults: AgentResult[];
  scoring: ScoringBreakdown;
  pipelineStage: string;
  generatedAt: string;
  isComplete: boolean;
}

export interface AgentResult {
  agentType: string;
  displayName: string;
  score: number;
  summary: string;
  bullets: string[];
  isSuccessful: boolean;
  duration: string;
}

export interface ScoringBreakdown {
  fundamentalScore: number;
  valuationScore: number;
  technicalScore: number;
  newsSentimentScore: number;
  riskScore: number;
  macroSectorScore: number;
  /** Live breakout/breakdown timing signal for this stock. 50 = no current trigger (normal). */
  breakoutScore: number;
  weightedTotal: number;
}

export interface PipelineStatus {
  runId: string;
  ticker: string;
  stage: string;
  agents: AgentStatus[];
  progressPercent: number;
  currentMessage?: string;
  startedAt: string;
}

export interface AgentStatus {
  agentType: string;
  displayName: string;
  isRunning: boolean;
  isComplete: boolean;
  hasError: boolean;
  score?: number;
}

export interface NewsItem {
  id: string;
  ticker: string;
  headline: string;
  summary: string;
  source: string;
  sentiment: 'Positive' | 'Neutral' | 'Negative';
  sentimentScore: number;
  publishedAt: string;
}

export interface ApiResponse<T> {
  success: boolean;
  data: T;
  error?: string;
}

export interface TickerSearchResult {
  symbol: string;
  name: string;
  isin?: string | null;
  exchange: string;
  quoteType: string;
}

export type AiProviderType = 'AzureFoundry' | 'Ollama';

export interface AiModelOption {
  id: string;
  provider: AiProviderType;
  displayName: string;
  modelName: string;
  isAvailable: boolean;
  isDefault: boolean;
  unavailableReason?: string | null;
}

export interface AiModelsResponse {
  success: boolean;
  data: AiModelOption[];
  activeModelId?: string | null;
}

export type BreakoutDirection = 'BullishBreakout' | 'BearishBreakdown';

/**
 * One screened stock that triggered a technical breakout or breakdown signal.
 * This is a technical pattern match only — not a guarantee of future
 * performance. Always shown with its confirming/contradicting evidence
 * and a suggested stop-loss for risk management.
 */
export interface BreakoutCandidate {
  ticker: string;
  name: string;
  sector: string;
  direction: BreakoutDirection;
  currentPrice: number;
  dayChangePercent: number;
  triggerLevel: number;
  breakoutPercent: number;
  volumeRatio: number;
  signalScore: number;
  rsi: number;
  macdConfirms: boolean;
  trendConfirms: boolean;
  evidence: string[];
  suggestedStopLoss: number;
  suggestedTarget: number;
  scannedAt: string;
}

export interface BreakoutScanResult {
  bullishBreakouts: BreakoutCandidate[];
  bearishBreakdowns: BreakoutCandidate[];
  stocksScanned: number;
  /** Data fetched fine, but no breakout/breakdown triggered — the normal, expected case. */
  stocksWithNoSignal: number;
  /** Genuine fetch failures only (ticker not found, Yahoo Finance unreachable, etc). */
  stocksFailed: number;
  scannedAt: string;
  durationSeconds: number;
}

export type DirectionOutcome = 'Correct' | 'Incorrect' | 'Inconclusive';

/** One graded checkpoint for one historical report — did the call turn out right? */
export interface CalibrationCheck {
  id: string;
  reportId: string;
  ticker: string;
  recommendation: string;
  confidence: string;
  horizonDays: number;
  reportGeneratedAt: string;
  checkDueAt: string;
  priceAtCall: number;
  priceAtCheck: number;
  actualChangePercent: number;
  predictedUpsideMin: number;
  predictedUpsideMax: number;
  directionOutcome: DirectionOutcome;
  withinPredictedRange: boolean;
  gradedAt: string | null;
}

/** Aggregate hit-rate stats for one horizon, optionally filtered by recommendation. */
export interface CalibrationStats {
  horizonDays: number;
  /** null = all recommendations combined */
  recommendationFilter: string | null;
  totalGraded: number;
  correctCount: number;
  incorrectCount: number;
  inconclusiveCount: number;
  withinRangeCount: number;
  averageActualChangePercent: number;
  /** null when there's no decisive sample yet — show "not enough data", never a fake 0%/100%. */
  hitRatePercent: number | null;
}

export interface CalibrationDashboard {
  statsByHorizon: CalibrationStats[];
  statsByRecommendationAndHorizon: CalibrationStats[];
  recentChecks: CalibrationCheck[];
  /** Checkpoints that exist but haven't matured (e.g. a 90-day check on a report from last week). */
  pendingCheckCount: number;
  totalReportsTracked: number;
  generatedAt: string;
}

