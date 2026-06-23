using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;

namespace IndiaResearchAI.Infrastructure.Repositories
{
    /// <summary>
    /// Thread-safe in-memory store for graded calibration checkpoints.
    /// Replace with EF Core + Azure SQL / Cosmos for production — same as
    /// InMemoryReportRepository, this is fine for a single-instance deployment
    /// but resets on restart.
    /// </summary>
    public class InMemoryCalibrationRepository : ICalibrationRepository
    {
        private readonly List<CalibrationCheck> _checks = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        public async Task SaveCheckAsync(CalibrationCheck check, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                var existing = _checks.FirstOrDefault(c => c.Id == check.Id);
                if (existing != null) _checks.Remove(existing);
                _checks.Add(check);
            }
            finally { _lock.Release(); }
        }

        public async Task<List<CalibrationCheck>> GetAllChecksAsync(CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _checks.ToList(); }
            finally { _lock.Release(); }
        }

        public async Task<List<CalibrationCheck>> GetChecksByReportIdAsync(string reportId, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _checks.Where(c => c.ReportId == reportId).ToList(); }
            finally { _lock.Release(); }
        }

        public async Task<bool> CheckExistsAsync(string reportId, CalibrationHorizon horizon, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try   { return _checks.Any(c => c.ReportId == reportId && c.Horizon == horizon); }
            finally { _lock.Release(); }
        }
    }
}
