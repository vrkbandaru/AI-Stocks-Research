using System.Text.Json;
using IndiaResearchAI.Core.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Infrastructure.Caching
{
    public class RedisCacheService : ICacheService
    {
        private readonly IDistributedCache _cache;
        private readonly ILogger<RedisCacheService> _logger;
        private static readonly JsonSerializerOptions _jsonOpts =
            new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public RedisCacheService(IDistributedCache cache, ILogger<RedisCacheService> logger)
        {
            _cache  = cache;
            _logger = logger;
        }

        public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
        {
            try
            {
                var bytes = await _cache.GetAsync(key, ct);
                if (bytes == null) return default;
                return JsonSerializer.Deserialize<T>(bytes, _jsonOpts);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Cache get failed for key {Key}", key);
                return default;
            }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
        {
            try
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(value, _jsonOpts);
                var opts  = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromMinutes(30)
                };
                await _cache.SetAsync(key, bytes, opts, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Cache set failed for key {Key}", key);
            }
        }

        public async Task RemoveAsync(string key, CancellationToken ct = default)
        {
            try   { await _cache.RemoveAsync(key, ct); }
            catch (Exception ex) { _logger.LogWarning(ex, "Cache remove failed for key {Key}", key); }
        }
    }

    /// <summary>Thread-safe in-memory fallback cache used when Redis is not configured.</summary>
    public class InMemoryCacheService : ICacheService
    {
        private readonly Dictionary<string, (object Value, DateTime Expiry)> _store = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                if (_store.TryGetValue(key, out var entry) && entry.Expiry > DateTime.UtcNow)
                    return (T)entry.Value;
                _store.Remove(key);
                return default;
            }
            finally { _lock.Release(); }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try { _store[key] = (value!, DateTime.UtcNow.Add(expiry ?? TimeSpan.FromMinutes(30))); }
            finally { _lock.Release(); }
        }

        public async Task RemoveAsync(string key, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try { _store.Remove(key); }
            finally { _lock.Release(); }
        }
    }
}
