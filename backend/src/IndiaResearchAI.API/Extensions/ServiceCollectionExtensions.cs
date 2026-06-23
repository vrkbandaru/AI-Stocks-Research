using IndiaResearchAI.Agents.BreakoutScanner;
using IndiaResearchAI.Agents.CorporateActions;
using IndiaResearchAI.Agents.Critic;
using IndiaResearchAI.Agents.DataIngestion;
using IndiaResearchAI.Agents.DataValidation;
using IndiaResearchAI.Agents.Fundamental;
using IndiaResearchAI.Agents.MacroSector;
using IndiaResearchAI.Agents.Memory;
using IndiaResearchAI.Agents.NewsSentiment;
using IndiaResearchAI.Agents.Orchestrator;
using IndiaResearchAI.Agents.Portfolio;
using IndiaResearchAI.Agents.Risk;
using IndiaResearchAI.Agents.Technical;
using IndiaResearchAI.Agents.Valuation;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Infrastructure.AIProviders;
using IndiaResearchAI.Infrastructure.Caching;
using IndiaResearchAI.Infrastructure.Repositories;
using IndiaResearchAI.Infrastructure.Services;

namespace IndiaResearchAI.API.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddIndiaResearchAI(
            this IServiceCollection services,
            IConfiguration config)
        {
            // ── Named HttpClients ─────────────────────────────────────────────

            // Yahoo Finance — browser-like headers required to avoid 403
            services.AddHttpClient("YahooFinance", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
                    "AppleWebKit/537.36 (KHTML, like Gecko) " +
                    "Chrome/124.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Accept",
                    "application/json,text/html,*/*;q=0.9");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language",
                    "en-US,en;q=0.9");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Referer",
                    "https://finance.yahoo.com/");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Origin",
                    "https://finance.yahoo.com");
            });

            // Azure AI Foundry — 60s timeout for LLM responses
            services.AddHttpClient("AzureFoundry", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(60);
            });

            // Ollama — local model, can be slow on CPU-only hosts
            services.AddHttpClient("Ollama", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(120);
            });

            // ── Multi-provider AI completion system ───────────────────────────
            // Each provider is registered once; AiCompletionService routes to
            // whichever model the user has selected via the Angular dropdown
            // (or the configured default if nothing has been selected yet).
            services.Configure<AzureFoundryOptions>(config.GetSection("AzureFoundry"));
            services.Configure<OllamaOptions>(config.GetSection("Ollama"));

            services.AddSingleton<IAiCompletionProvider, AzureFoundryProvider>();
            services.AddSingleton<IAiCompletionProvider, OllamaProvider>();

            // AiCompletionService implements both IAiCompletionService (new, full API)
            // and IAzureFoundryService (deprecated alias agents already depend on),
            // so the same singleton instance satisfies both — no agent code changes needed.
            services.AddSingleton<AiCompletionService>();
            services.AddSingleton<IAiCompletionService>(sp => sp.GetRequiredService<AiCompletionService>());
            services.AddSingleton<IAzureFoundryService>(sp => sp.GetRequiredService<AiCompletionService>());

            // ── Cache ─────────────────────────────────────────────────────────
            var redisConn = config.GetConnectionString("Redis");
            if (!string.IsNullOrWhiteSpace(redisConn))
            {
                services.AddStackExchangeRedisCache(opt => opt.Configuration = redisConn);
                services.AddSingleton<ICacheService, RedisCacheService>();
            }
            else
            {
                services.AddDistributedMemoryCache();
                services.AddSingleton<ICacheService, InMemoryCacheService>();
            }

            // ── Infrastructure services ───────────────────────────────────────
            // Singleton so the Yahoo crumb/cookie is cached across requests
            services.AddSingleton<IDataIngestionService,  DataIngestionService>();
            services.AddSingleton<IDataValidationService, DataValidationService>();
            services.AddSingleton<IReportRepository,      InMemoryReportRepository>();
            services.AddSingleton<ICalibrationRepository, InMemoryCalibrationRepository>();
            services.AddSingleton<ICalibrationService,    CalibrationService>();

            // ── 12 Agents (transient — fresh per pipeline run) ───────────────
            services.AddTransient<DataIngestionAgent>();      // Agent  1
            services.AddTransient<DataValidationAgent>();     // Agent  2
            services.AddTransient<FundamentalAgent>();        // Agent  3
            services.AddTransient<ValuationAgent>();          // Agent  4
            services.AddTransient<TechnicalAgent>();          // Agent  5
            services.AddTransient<NewsSentimentAgent>();      // Agent  6
            services.AddTransient<RiskAgent>();               // Agent  7
            services.AddTransient<MacroSectorAgent>();        // Agent  8
            services.AddTransient<CorporateActionsAgent>();   // Agent  9
            services.AddTransient<MemoryAgent>();             // Agent 10
            services.AddTransient<BreakoutContextAgent>();    // Agent 11 — per-stock breakout/breakdown timing
            services.AddTransient<CriticAgent>();             // Agent 12
            services.AddTransient<PortfolioAgent>();          // Agent 13

            // ── Orchestrator ──────────────────────────────────────────────────
            services.AddTransient<IOrchestratorAgent, OrchestratorAgent>();

            // Agent 13 — Breakout Scanner (universe-level, not per-stock)
            services.AddSingleton<IBreakoutScannerAgent, BreakoutScannerAgent>();

            return services;
        }
    }
}
