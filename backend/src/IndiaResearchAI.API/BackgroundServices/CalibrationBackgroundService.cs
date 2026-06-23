using IndiaResearchAI.Core.Interfaces;

namespace IndiaResearchAI.API.BackgroundServices
{
    /// <summary>
    /// Periodically checks whether any completed report has reached a
    /// 7/30/90-day calibration checkpoint, and grades it against the live
    /// price if so. Runs on a fixed interval rather than exact schedule —
    /// "due" checkpoints accumulate harmlessly between runs and are caught
    /// up on the next tick, so a missed run (e.g. during a deploy) never
    /// loses data, it just grades slightly late.
    /// </summary>
    public class CalibrationBackgroundService : BackgroundService
    {
        // Checking once an hour is more than enough resolution for day-granularity
        // checkpoints, and keeps this cheap — it's mostly idle, only doing real
        // work (a live price fetch) for reports that just crossed a 7/30/90 day boundary.
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CalibrationBackgroundService> _logger;

        public CalibrationBackgroundService(
            IServiceScopeFactory scopeFactory,
            ILogger<CalibrationBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger       = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Calibration background service started — checking every {Interval}", CheckInterval);

            // Run once shortly after startup too, so newly-matured checkpoints
            // from before a restart get caught up without waiting a full hour.
            await RunOnceAsync(stoppingToken);

            using var timer = new PeriodicTimer(CheckInterval);
            while (!stoppingToken.IsCancellationRequested &&
                   await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }

        private async Task RunOnceAsync(CancellationToken ct)
        {
            try
            {
                // ICalibrationService is registered as scoped/singleton-safe-to-resolve
                // dependencies, but we still create a DI scope here — standard practice
                // for a long-lived BackgroundService calling into request-style services.
                using var scope = _scopeFactory.CreateScope();
                var calibration = scope.ServiceProvider.GetRequiredService<ICalibrationService>();

                var graded = await calibration.RunDueChecksAsync(ct);
                if (graded > 0)
                    _logger.LogInformation("Calibration run complete — graded {Count} checkpoint(s)", graded);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown — not an error.
            }
            catch (Exception ex)
            {
                // Never let a transient failure (e.g. Yahoo Finance hiccup) crash
                // the background service — log and retry on the next tick.
                _logger.LogError(ex, "Calibration run failed — will retry next interval");
            }
        }
    }
}
