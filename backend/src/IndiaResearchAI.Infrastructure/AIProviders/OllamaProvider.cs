using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IndiaResearchAI.Core.Enums;
using IndiaResearchAI.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IndiaResearchAI.Infrastructure.AIProviders
{
    public class OllamaOptions
    {
        /// <summary>Base URL of the Ollama server. Default local install: http://localhost:11434</summary>
        public string Endpoint    { get; set; } = "http://localhost:11434";
        /// <summary>Default model tag used if none is explicitly selected, e.g. "llama3.1", "mistral", "phi3".</summary>
        public string ModelName   { get; set; } = "llama3.1";
        public int    MaxTokens   { get; set; } = 1024;
        public double Temperature { get; set; } = 0.3;
    }

    internal sealed class OllamaChatRequest
    {
        [JsonPropertyName("model")]    public string Model { get; set; } = string.Empty;
        [JsonPropertyName("messages")] public List<OllamaMessage> Messages { get; set; } = new();
        [JsonPropertyName("stream")]   public bool   Stream { get; set; } = false;
        [JsonPropertyName("options")]  public OllamaModelOptions Options { get; set; } = new();
    }

    internal sealed class OllamaModelOptions
    {
        [JsonPropertyName("temperature")] public double Temperature { get; set; }
        [JsonPropertyName("num_predict")] public int    NumPredict  { get; set; }
    }

    internal sealed class OllamaMessage
    {
        [JsonPropertyName("role")]    public string Role    { get; set; } = string.Empty;
        [JsonPropertyName("content")] public string Content { get; set; } = string.Empty;
    }

    internal sealed class OllamaChatResponse
    {
        [JsonPropertyName("message")] public OllamaMessage? Message { get; set; }
        [JsonPropertyName("done")]     public bool Done { get; set; }
    }

    internal sealed class OllamaTagsResponse
    {
        [JsonPropertyName("models")] public List<OllamaModelInfo>? Models { get; set; }
    }

    internal sealed class OllamaModelInfo
    {
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// Ollama local LLM provider — for self-hosted / offline / private models.
    /// REST endpoint: POST {Endpoint}/api/chat
    /// List models:   GET  {Endpoint}/api/tags
    /// </summary>
    public class OllamaProvider : IAiCompletionProvider
    {
        private readonly OllamaOptions          _options;
        private readonly IHttpClientFactory     _httpFactory;
        private readonly ILogger<OllamaProvider> _logger;

        public AiProviderType ProviderType => AiProviderType.Ollama;

        public OllamaProvider(
            IOptions<OllamaOptions> options,
            IHttpClientFactory      httpFactory,
            ILogger<OllamaProvider> logger)
        {
            _options     = options.Value;
            _httpFactory = httpFactory;
            _logger      = logger;
        }

        public async Task<string> ChatAsync(
            string modelName, string systemPrompt, string userMessage, CancellationToken ct = default)
        {
            var model = string.IsNullOrWhiteSpace(modelName) ? _options.ModelName : modelName;
            var url   = $"{_options.Endpoint.TrimEnd('/')}/api/chat";

            try
            {
                var body = new OllamaChatRequest
                {
                    Model  = model,
                    Stream = false,
                    Options = new OllamaModelOptions
                    {
                        Temperature = _options.Temperature,
                        NumPredict  = _options.MaxTokens
                    },
                    Messages =
                    {
                        new OllamaMessage { Role = "system", Content = systemPrompt },
                        new OllamaMessage { Role = "user",   Content = userMessage  }
                    }
                };

                var json    = JsonSerializer.Serialize(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var http = _httpFactory.CreateClient("Ollama");
                http.Timeout = TimeSpan.FromSeconds(120); // local models can be slow on CPU

                using var resp = await http.PostAsync(url, content, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    var err = await resp.Content.ReadAsStringAsync(ct);
                    _logger.LogError("Ollama {Status} for model {Model}: {Body}", (int)resp.StatusCode, model, err);
                    return $"AI analysis unavailable (Ollama HTTP {(int)resp.StatusCode}). " +
                           $"Is the model '{model}' pulled? Run: ollama pull {model}";
                }

                var respJson = await resp.Content.ReadAsStringAsync(ct);
                var parsed   = JsonSerializer.Deserialize<OllamaChatResponse>(respJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return parsed?.Message?.Content?.Trim() ?? string.Empty;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Ollama server unreachable at {Endpoint}", _options.Endpoint);
                return $"AI analysis unavailable — Ollama server not reachable at {_options.Endpoint}. " +
                        "Ensure Ollama is running (run 'ollama serve').";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ollama call failed for model {Model}", model);
                return $"AI analysis unavailable ({ex.GetType().Name}).";
            }
        }

        public async Task<bool> IsAvailableAsync(CancellationToken ct = default)
        {
            try
            {
                var http = _httpFactory.CreateClient("Ollama");
                http.Timeout = TimeSpan.FromSeconds(5);
                var resp = await http.GetAsync($"{_options.Endpoint.TrimEnd('/')}/api/tags", ct);
                return resp.IsSuccessStatusCode;
            }
            catch { return false; }
        }

        public async Task<List<string>> ListModelsAsync(CancellationToken ct = default)
        {
            try
            {
                var http = _httpFactory.CreateClient("Ollama");
                http.Timeout = TimeSpan.FromSeconds(5);
                var json = await http.GetStringAsync($"{_options.Endpoint.TrimEnd('/')}/api/tags", ct);
                var parsed = JsonSerializer.Deserialize<OllamaTagsResponse>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return parsed?.Models?.Select(m => m.Name).ToList() ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not list Ollama models — is the server running?");
                return new List<string>();
            }
        }
    }
}
