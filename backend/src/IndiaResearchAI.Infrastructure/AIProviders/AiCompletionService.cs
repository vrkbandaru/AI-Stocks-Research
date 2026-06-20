using System.Text.Json;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Infrastructure.AIProviders
{
    /// <summary>
    /// Routes chat completions to whichever provider/model is currently selected.
    /// This is what every agent injects — agents never talk to Azure or Ollama directly.
    ///
    /// Selection is process-wide (in-memory) and changes immediately via
    /// POST /api/ai-models/select — exactly what the Angular dropdown calls.
    /// </summary>
    public class AiCompletionService : IAiCompletionService, IAzureFoundryService
    {
        private readonly IEnumerable<IAiCompletionProvider> _providers;
        private readonly AzureFoundryOptions                _azureOptions;
        private readonly OllamaOptions                      _ollamaOptions;
        private readonly ILogger<AiCompletionService>       _logger;

        private static readonly JsonSerializerOptions _jsonOpts = new() { WriteIndented = true };

        // Process-wide active selection. Thread-safe via lock for the rare write case.
        private readonly object _lock = new();
        private AiModelOption? _activeModel;

        public AiCompletionService(
            IEnumerable<IAiCompletionProvider>        providers,
            Microsoft.Extensions.Options.IOptions<AzureFoundryOptions> azureOptions,
            Microsoft.Extensions.Options.IOptions<OllamaOptions>       ollamaOptions,
            ILogger<AiCompletionService>              logger)
        {
            _providers     = providers;
            _azureOptions  = azureOptions.Value;
            _ollamaOptions = ollamaOptions.Value;
            _logger        = logger;
        }

        public AiModelOption? GetActiveModel()
        {
            lock (_lock) { return _activeModel; }
        }

        public async Task<List<AiModelOption>> GetAvailableModelsAsync(CancellationToken ct = default)
        {
            var options = new List<AiModelOption>();

            foreach (var provider in _providers)
            {
                bool available;
                List<string> models;
                try
                {
                    available = await provider.IsAvailableAsync(ct);
                    models    = available ? await provider.ListModelsAsync(ct) : new List<string>();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Provider {Provider} probe failed", provider.ProviderType);
                    available = false;
                    models    = new List<string>();
                }

                if (provider.ProviderType == AiProviderType.AzureFoundry)
                {
                    if (!models.Any() && !string.IsNullOrWhiteSpace(_azureOptions.ModelName))
                        models = new List<string> { _azureOptions.ModelName };

                    if (!models.Any())
                    {
                        options.Add(new AiModelOption
                        {
                            Id = "azure-unconfigured",
                            Provider = AiProviderType.AzureFoundry,
                            DisplayName = "Azure AI Foundry (not configured)",
                            ModelName = "",
                            IsAvailable = false,
                            UnavailableReason = "Set AzureFoundry:Endpoint and ApiKey in appsettings.json"
                        });
                    }
                    else
                    {
                        foreach (var m in models)
                            options.Add(new AiModelOption
                            {
                                Id = $"azure-{m}",
                                Provider = AiProviderType.AzureFoundry,
                                DisplayName = $"Azure · {m}",
                                ModelName = m,
                                IsAvailable = available,
                                UnavailableReason = available ? null : "Azure AI Foundry endpoint unreachable or key invalid"
                            });
                    }
                }
                else if (provider.ProviderType == AiProviderType.Ollama)
                {
                    if (!models.Any())
                    {
                        options.Add(new AiModelOption
                        {
                            Id = "ollama-unavailable",
                            Provider = AiProviderType.Ollama,
                            DisplayName = "Ollama (server not running)",
                            ModelName = _ollamaOptions.ModelName,
                            IsAvailable = false,
                            UnavailableReason = $"Could not reach Ollama at {_ollamaOptions.Endpoint}. Run 'ollama serve'."
                        });
                    }
                    else
                    {
                        foreach (var m in models)
                            options.Add(new AiModelOption
                            {
                                Id = $"ollama-{m}",
                                Provider = AiProviderType.Ollama,
                                DisplayName = $"Ollama · {m} (local)",
                                ModelName = m,
                                IsAvailable = true
                            });
                    }
                }
            }

            // Mark a sensible default: first available option, prefer Azure if both work
            if (!options.Any(o => o.IsDefault))
            {
                var defaultOpt = options.FirstOrDefault(o => o.IsAvailable && o.Provider == AiProviderType.AzureFoundry)
                               ?? options.FirstOrDefault(o => o.IsAvailable);
                if (defaultOpt != null) defaultOpt.IsDefault = true;
            }

            // If nothing is actively selected yet, auto-select the default
            lock (_lock)
            {
                if (_activeModel == null)
                    _activeModel = options.FirstOrDefault(o => o.IsDefault) ?? options.FirstOrDefault();
            }

            return options;
        }

        public async Task<AiModelOption?> SetActiveModelAsync(string modelId, CancellationToken ct = default)
        {
            var all = await GetAvailableModelsAsync(ct);
            var match = all.FirstOrDefault(o => o.Id == modelId);
            if (match == null)
            {
                _logger.LogWarning("Requested AI model id {ModelId} not found among available models", modelId);
                return null;
            }

            lock (_lock) { _activeModel = match; }
            _logger.LogInformation("Active AI model switched to {DisplayName} ({Provider}/{Model})",
                match.DisplayName, match.Provider, match.ModelName);
            return match;
        }

        public async Task<string> ChatAsync(string systemPrompt, string userMessage, CancellationToken ct = default)
        {
            AiModelOption? active;
            lock (_lock) { active = _activeModel; }

            // Lazily resolve default if nothing selected yet (e.g. first call after startup)
            if (active == null)
            {
                await GetAvailableModelsAsync(ct);
                lock (_lock) { active = _activeModel; }
            }

            if (active == null || !active.IsAvailable)
                return "AI summary unavailable — no AI model is currently configured or reachable. " +
                       "Check Settings → AI Model in the app, or appsettings.json.";

            var provider = _providers.FirstOrDefault(p => p.ProviderType == active.Provider);
            if (provider == null)
                return $"AI summary unavailable — provider {active.Provider} not registered.";

            return await provider.ChatAsync(active.ModelName, systemPrompt, userMessage, ct);
        }

        public async Task<string> AnalyzeWithContextAsync(
            string prompt, Dictionary<string, object> context, CancellationToken ct = default)
        {
            var contextJson = JsonSerializer.Serialize(context, _jsonOpts);
            var fullPrompt  = $"{prompt}\n\nContext Data (JSON):\n{contextJson}";

            return await ChatAsync(
                "You are an expert Indian equity research analyst. " +
                "Provide structured, evidence-based, concise analysis. " +
                "Focus on NSE/BSE listed companies and India-specific macro context. " +
                "Keep responses under 3 sentences unless instructed otherwise.",
                fullPrompt, ct);
        }
    }
}
