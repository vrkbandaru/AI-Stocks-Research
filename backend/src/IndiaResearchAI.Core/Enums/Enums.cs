namespace IndiaResearchAI.Core.Enums
{
    public enum Recommendation  { Buy, Hold, Sell }
    public enum ConfidenceLevel { Low, Medium, High }

    public enum AgentType
    {
        DataIngestion, DataValidation, Fundamental, Valuation,
        Technical, NewsSentiment, Risk, MacroSector, Critic, Portfolio,
        CorporateActions, Memory, BreakoutScanner
    }

    public enum PipelineStage
    {
        UniverseSelection, DataCollection, Validation,
        ParallelAnalysis, Debate, EvidenceMerge, Recommendation, Complete
    }

    public enum SentimentLabel { Positive, Neutral, Negative }
    public enum Exchange        { NSE, BSE }

    public enum Sector
    {
        Defense, Aerospace, Renewable, Energy, Technology,
        Banking, FMCG, Infrastructure, Telecom, Healthcare, Auto, Other
    }

    /// <summary>Which AI backend serves chat completions for the agent pipeline.</summary>
    public enum AiProviderType
    {
        AzureFoundry,
        Ollama
    }
}
