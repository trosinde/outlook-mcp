using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Health;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Manager.Hosting;

/// <summary>
/// Checks Outlook at start and every 30 seconds (outlook-adapter spec, design D8). Read-only: the adapter's status
/// check never starts Outlook. The tray shows the state.
/// </summary>
internal sealed partial class OutlookHealthMonitor(IAdapterSource host, TimeProvider time, ILogger<OutlookHealthMonitor> logger) : BackgroundService
{
    private AdapterStatus? _status;

    /// <summary>Raised on a background thread whenever the state changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Null until the first check finished.</summary>
    public AdapterStatus? Status => _status;

    public AdapterState? State => _status?.State;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CheckAsync(stoppingToken).ConfigureAwait(false);
            try
            {
                await Task.Delay(OutlookHealth.PollInterval, time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        AdapterStatus status;
        if (host.Adapter is not { } adapter)
        {
            status = new AdapterStatus(AdapterState.Unreachable, null, "No adapter loaded.");
        }
        else
        {
            try
            {
                status = await adapter.GetStatusAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
#pragma warning disable CA1031 // A failing check must not stop the monitor; the tray then shows "does not answer".
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogCheckFailed(logger, ex);
                status = new AdapterStatus(AdapterState.Unreachable);
            }
        }

        var previous = _status;
        _status = status;
        if (previous?.State != status.State)
        {
            LogStateChanged(logger, status.State);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outlook state: {State}")]
    private static partial void LogStateChanged(ILogger logger, AdapterState state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outlook state check failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
