using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IndiaResearchAI.Infrastructure.AIProviders
{
    public class AzureFoundryOptions
    {
        /// <summary>Base URL — https://YOUR-RESOURCE.openai.azure.com (no path suffix).</summary>
        public string Endpoint { get; set; } = string.Empty;
        public string ApiKey  { get; set; } = string.Empty;
        /// <summary>Default deployment name used if none is explicitly selected.</summary>
        public string ModelName   { get; set; } = string.Empty;
        public int    MaxTokens   { get; set; } = 1024;
        public double Temperature { get; set; } = 0.3;
        /// <summary>Comma-separated extra deployment names to also expose in the dropdown.</summary>
        public string AdditionalDeployments { get; set; } = string.Empty;
    }

    internal sealed class ChatRequest
    {
        [JsonPropertyName("messages")]    public List<ChatMessage> Messages { get; set; } = new();
        [JsonPropertyName("max_tokens")]  public int    MaxTokens   { get; set; }
        [JsonPropertyName("temperature")] public double Temperature { get; set; }
    }

    internal sealed class ChatMessage
    {
        [JsonPropertyName("role")]    public string Role    { get; set; } = string.Empty;
        [JsonPropertyName("content")] public string Content { get; set; } = string.Empty;
    }

    internal sealed class ChatResponse
    {
        [JsonPropertyName("choices")] public List<ChatResponseChoice>? Choices { get; set; }
    }

    internal sealed class ChatResponseChoice
    {
        [JsonPropertyName("message")] public ChatMessage? Message { get; set; }
    }

    /// <summary>
    /// Azure AI Foundry / Azure OpenAI provider.
    /// REST endpoint: POST {Endpoint}/openai/deployments/{deployment}/chat/completions?api-version=2024-10-21
    /// </summary>
    public class AzureFoundryProvider : IAiCompletionProvider
    {
        private readonly AzureFoundryOptions          _options;
        private readonly IHttpClientFactory           _httpFactory;
        private readonly ILogger<AzureFoundryProvider> _logger;

        public AiProviderType ProviderType => AiProviderType.AzureFoundry;

        public AzureFoundryProvider(
            IOptions<AzureFoundryOptions> options,
            IHttpClientFactory            httpFactory,
            ILogger<AzureFoundryProvider> logger)
        {
            _options     = options.Value;
            _httpFactory = httpFactory;
            _logger      = logger;
        }

        private bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_options.Endpoint) &&
            !string.IsNullOrWhiteSpace(_options.ApiKey) &&
            !_options.ApiKey.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);

        public async Task<string> ChatAsync(
            string modelName, string systemPrompt, string userMessage, CancellationToken ct = default)
        {
            if (!IsConfigured)
                return "AI summary unavailable — Azure AI Foundry is not configured in appsettings.json.";

            var deployment = string.IsNullOrWhiteSpace(modelName) ? _options.ModelName : modelName;
            var baseUrl    = _options.Endpoint.TrimEnd('/');
            var url        = $"{baseUrl}/openai/deployments/{deployment}/chat/completions?api-version=2024-10-21";

            try
            {
                var body = new ChatRequest
                {
                    MaxTokens   = _options.MaxTokens,
                    Temperature = _options.Temperature,
                    Messages =
                    {
                        new ChatMessage { Role = "system", Content = systemPrompt },
                        new ChatMessage { Role = "user",   Content = userMessage  }
                    }
                };

                var json    = JsonSerializer.Serialize(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var http = _httpFactory.CreateClient("AzureFoundry");
                http.DefaultRequestHeaders.Clear();
                http.DefaultRequestHeaders.Add("api-key", _options.ApiKey);

                using var resp = await http.PostAsync(url, content, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    var err = await resp.Content.ReadAsStringAsync(ct);
                    _logger.LogError("Azure Foundry {Status} for deployment {Deployment}: {Body}",
                        (int)resp.StatusCode, deployment, err);
                    return $"AI analysis unavailable (HTTP {(int)resp.StatusCode}: {resp.ReasonPhrase}).";
                }

                var respJson = await resp.Content.ReadAsStringAsync(ct);
                var parsed   = JsonSerializer.Deserialize<ChatResponse>(respJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return parsed?.Choices?.FirstOrDefault()?.Message?.Content?.Trim() ?? string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Azure Foundry call failed for deployment {Deployment}", deployment);
                return $"AI analysis unavailable ({ex.GetType().Name}).";
            }
        }

        public async Task<bool> IsAvailableAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return false;
            try
            {
                var result = await ChatAsync(_options.ModelName, "You are a test.", "Reply OK", ct);
                return !result.StartsWith("AI analysis unavailable", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public Task<List<string>> ListModelsAsync(CancellationToken ct = default)
        {
            // Azure doesn't expose a public "list deployments" call without management API auth,
            // so we surface the configured default + any extras from appsettings.
            var models = new List<string>();
            if (!string.IsNullOrWhiteSpace(_options.ModelName))
                models.Add(_options.ModelName);

            if (!string.IsNullOrWhiteSpace(_options.AdditionalDeployments))
                models.AddRange(_options.AdditionalDeployments
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

            return Task.FromResult(models.Distinct().ToList());
        }
    }
}
