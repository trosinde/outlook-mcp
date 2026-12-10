using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Vacation;

namespace OutlookMcp.Manager.Hosting;

/// <summary>
/// Daily housekeeping (spec section 7): audit entries older than the retention are deleted, and so are the vacation
/// helper's entries of occurrences that started before it (design D6); log level Debug falls back to Information
/// after 24 hours.
/// </summary>
internal sealed partial class Maintenance(
    SettingsStore settings, SqliteAuditLog audit, SqliteVacationHandledStore vacation, TimeProvider time, ILogger<Maintenance> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        settings.Changed += (_, _) => ApplyLogLevel();
        while (!stoppingToken.IsCancellationRequested)
        {
            ApplyLogLevel();
            try
            {
                var days = Math.Clamp(settings.Current.AuditRetentionDays, 1, 3650);
                var cutoff = time.GetUtcNow().AddDays(-days);
                var removed = await audit.DeleteOlderThanAsync(cutoff, stoppingToken).ConfigureAwait(false);
                removed += await vacation.DeleteStartedBeforeAsync(cutoff, stoppingToken).ConfigureAwait(false);
                LogRetention(logger, removed, days);
            }
            catch (Microsoft.Data.Sqlite.SqliteException ex)
            {
                LogRetentionFailed(logger, ex);
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(1), time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void ApplyLogLevel()
    {
        var now = time.GetUtcNow();
        var action = LogLevelRule.Evaluate(settings.Current, now);
        if (action != LogLevelRule.Action.Keep)
        {
            settings.Update(s => LogLevelRule.Apply(s, action, now));
            return; // Changed applies the level again
        }

        ManagerLogging.Level.MinimumLevel = ManagerLogging.Parse(settings.Current.LogLevel);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Audit retention: {Removed} entries older than {Days} days removed")]
    private static partial void LogRetention(ILogger logger, int removed, int days);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audit retention failed")]
    private static partial void LogRetentionFailed(ILogger logger, Exception exception);
}
