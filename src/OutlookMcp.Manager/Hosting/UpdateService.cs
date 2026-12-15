using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Hosting;
using System.Windows;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Updates;
using OutlookMcp.Manager.Resources;
using Velopack;
using Velopack.Sources;

namespace OutlookMcp.Manager.Hosting;

internal enum UpdateState
{
    Portable,
    Checking,
    UpToDate,
    Available,
    Applying,
    Failed,
}

/// <summary>
/// Updates from the GitHub releases of the repository (design D5 of add-main-window), same as the other MCP servers.
/// Only the installed copy updates; the portable zip links to the release page.
/// </summary>
internal sealed partial class UpdateService : ObservableObject
{
    public const string ReleasePage = "https://github.com/trosinde/outlook-mcp/releases";

    private readonly UpdateManager? _manager;
    private UpdateInfo? _pending;

    private UpdateService(UpdateManager? manager)
    {
        _manager = manager;
        State = manager is null ? UpdateState.Portable : UpdateState.UpToDate;
    }

    /// <summary>Velopack manager when this copy was installed by the setup; otherwise portable.</summary>
    public static UpdateService Create()
    {
        try
        {
            var manager = new UpdateManager(new GithubSource("https://github.com/trosinde/outlook-mcp", null, UpdatePolicy.IncludePrereleases(McpSession.ServerVersion.Split('+')[0])));
            return new UpdateService(manager.IsInstalled && !manager.IsPortable ? manager : null);
        }
#pragma warning disable CA1031 // Dev build or broken install: run without updates rather than not at all.
        catch (Exception)
#pragma warning restore CA1031
        {
            return new UpdateService(null);
        }
    }

    public bool IsInstalled => _manager is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanApply))]
    public partial UpdateState State { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? AvailableVersion { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? Error { get; private set; }

    public bool CanApply => State == UpdateState.Available;

    /// <summary>Text after "v1.2.3 · " in the footer and on Settings.</summary>
    public string StatusText => State switch
    {
        UpdateState.Portable => Strings.Text("UpdatePortable"),
        UpdateState.Checking => Strings.Text("UpdateChecking"),
        UpdateState.UpToDate => Strings.Text("UpdateUpToDate"),
        UpdateState.Available => Strings.Text("UpdateAvailableFormat", AvailableVersion),
        UpdateState.Applying => Strings.Text("UpdateApplying"),
        _ => Strings.Text("UpdateFailedFormat", Error),
    };

    public async Task CheckAsync(CancellationToken ct = default)
    {
        if (_manager is null || State is UpdateState.Applying or UpdateState.Checking)
        {
            return;
        }

        State = UpdateState.Checking;
        try
        {
            _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(true);
            AvailableVersion = _pending?.TargetFullRelease.Version.ToString();
            Error = null;
            State = _pending is null ? UpdateState.UpToDate : UpdateState.Available;
        }
#pragma warning disable CA1031 // Network, GitHub or Velopack: any failure only shows "Updates: error" in the footer.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Error = ex.Message;
            State = UpdateState.Failed;
        }
    }

    /// <summary>Downloads, applies and restarts. Only after the user clicked "Install update".</summary>
    /// <summary>
    /// Footer and Settings: asks first (family update standard); nothing is downloaded when the user says no.
    /// Velopack stops the bridges running from the install folder before it swaps the files; the Manager comes back
    /// in the tray and the AI clients start the bridge again on their next call.
    /// </summary>
    public async Task ConfirmAndApplyAsync(CancellationToken ct = default)
    {
        if (!CanApply)
        {
            return;
        }

        var answer = MessageBox.Show(
            Strings.Text("UpdateConfirmFormat", AvailableVersion, McpSession.ServerVersion.Split('+')[0]),
            Strings.Text("UpdateConfirmTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            await ApplyAsync(ct).ConfigureAwait(true);
        }
    }

    public async Task ApplyAsync(CancellationToken ct = default)
    {
        if (_manager is null || _pending is null || State != UpdateState.Available)
        {
            return;
        }

        State = UpdateState.Applying;
        try
        {
            await _manager.DownloadUpdatesAsync(_pending, null, ct).ConfigureAwait(true);
            _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
        }
#pragma warning disable CA1031 // Any failure is shown; the running version stays.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Error = ex.Message;
            State = UpdateState.Failed;
        }
    }
}

/// <summary>Checks at start and every 6 hours (deployment spec: update from the window).</summary>
internal sealed class UpdateCheck(UpdateService updates, Platform.UiDispatcher ui, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!updates.IsInstalled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            ui.Post(() => _ = updates.CheckAsync(stoppingToken));
            try
            {
                await Task.Delay(UpdatePolicy.CheckInterval, time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
