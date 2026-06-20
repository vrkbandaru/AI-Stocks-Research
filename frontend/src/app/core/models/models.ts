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

