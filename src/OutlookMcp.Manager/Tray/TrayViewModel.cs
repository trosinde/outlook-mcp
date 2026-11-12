using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Tray;

/// <summary>State and commands of the tray menu (UI template screen 7; window entries follow in milestone 4).</summary>
internal sealed partial class TrayViewModel : ObservableObject
{
    private readonly AutostartManager _autostart;
    private readonly PipeServer _server;
    private readonly ApprovalService _approvals;
    private readonly SettingsStore _settings;
    private readonly IAppShutdown _shutdown;
    private readonly UiDispatcher _ui;
    private readonly ManagerEnvironment _environment;
    private readonly ILogger<TrayViewModel> _logger;

    public TrayViewModel(
        AutostartManager autostart,
        PipeServer server,
        ApprovalService approvals,
        SettingsStore settings,
        IAppShutdown shutdown,
        UiDispatcher ui,
        ManagerEnvironment environment,
        ILogger<TrayViewModel> logger)
    {
        _autostart = autostart;
        _server = server;
        _approvals = approvals;
        _settings = settings;
        _shutdown = shutdown;
        _ui = ui;
        _environment = environment;
        _logger = logger;

        IsAutostartEnabled = ReadAutostart();
        IsReadOnly = settings.Current.ReadOnly;
        Refresh();
        server.SessionsChanged += (_, _) => _ui.Post(Refresh);
        approvals.PendingChanged += (_, _) => _ui.Post(Refresh);
        settings.Changed += (_, _) => _ui.Post(() => IsReadOnly = _settings.Current.ReadOnly);
    }

    /// <summary>Shown as checked only when the Run entry points at this very exe (decision 0007).</summary>
    [ObservableProperty]
    public partial bool IsAutostartEnabled { get; private set; }

    /// <summary>"Nur lesen" (spec section 5): hides every changing tool from the clients.</summary>
    [ObservableProperty]
    public partial bool IsReadOnly { get; private set; }

    /// <summary>Yellow tray icon while true (spec section 6).</summary>
    [ObservableProperty]
    public partial bool HasPendingApprovals { get; private set; }

    [ObservableProperty]
    public partial string PendingText { get; private set; } = Strings.Pending(0);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip))]
    public partial string StatusText { get; private set; } = string.Empty;

    public string ToolTip => $"{ProductInfo.DisplayName} – {StatusText}";

    /// <summary>Hint when settings.json was unreadable at start and replaced by defaults.</summary>
    public bool SettingsWereBroken => _settings.BrokenBackup is not null;

    [RelayCommand]
    private void ToggleAutostart()
    {
        try
        {
            if (IsAutostartEnabled)
            {
                _autostart.Disable();
            }
            else
            {
                _autostart.Enable(_environment.ExecutablePath);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            LogAutostartFailed(_logger, ex);
        }

        IsAutostartEnabled = ReadAutostart();
    }

    [RelayCommand]
    private void ToggleReadOnly()
    {
        try
        {
            var saved = _settings.Update(s => s.ReadOnly = !s.ReadOnly);
            IsReadOnly = saved.ReadOnly;
        }
        catch (IOException ex)
        {
            LogSettingsFailed(_logger, ex);
        }
    }

    [RelayCommand]
    private void ShowApprovals() => _approvals.ShowAll();

    [RelayCommand]
    private void Exit() => _shutdown.Request();

    private void Refresh()
    {
        var pending = _approvals.PendingCount;
        HasPendingApprovals = pending > 0;
        PendingText = Strings.Pending(pending);
        var clients = _server.ActiveSessions == 0 ? Strings.TrayStatusReady : Strings.Clients(_server.ActiveSessions);
        StatusText = pending > 0 ? $"{Strings.StatusPending(pending)} · {clients}" : clients;
    }

    private bool ReadAutostart() => _autostart.GetState(_environment.ExecutablePath) == AutostartState.On;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Autostart could not be changed")]
    private static partial void LogAutostartFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Settings could not be saved")]
    private static partial void LogSettingsFailed(ILogger logger, Exception exception);
}
