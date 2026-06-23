using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;

namespace IndiaResearchAI.Infrastructure.Repositories
{
    /// <summary>
    /// Thread-safe in-memory repository.
    /// Replace with EF Core + Azure SQL / Cosmos for production.
    /// </summary>
    public class InMemoryReportRepository : IReportRepository
    {
        private readonly List<StockReport> _reports = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        public async Task SaveAsync(StockReport report, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                var existing = _reports.FirstOrDefault(r => r.Id == report.Id);
                if (existing != null) _reports.Remove(existing);
                _reports.Add(report);
            }
            finally { _lock.Release(); }
        }

        public async Task<StockReport?> GetByIdAsync(string id, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _reports.FirstOrDefault(r => r.Id == id); }
            finally { _lock.Release(); }
        }

        public async Task<StockReport?> GetLatestAsync(string ticker, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _reports.Where(r => r.Ticker == ticker).MaxBy(r => r.GeneratedAt); }
            finally { _lock.Release(); }
        }

        public async Task<List<StockReport>> GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                return _reports
                    .OrderByDescending(r => r.GeneratedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }
            finally { _lock.Release(); }
        }

        public async Task<List<StockReport>> GetByTickerAsync(string ticker, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                return _reports
                    .Where(r => r.Ticker == ticker)
                    .OrderByDescending(r => r.GeneratedAt)
                    .ToList();
            }
            finally { _lock.Release(); }
        }

        public async Task<List<StockReport>> GetAllUngatedAsync(CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _reports.ToList(); }
            finally { _lock.Release(); }
        }
    }
}
