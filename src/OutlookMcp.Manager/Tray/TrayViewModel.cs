using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Health;
using OutlookMcp.Core.Stores;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Vacation;

namespace OutlookMcp.Manager.Tray;

/// <summary>
/// State and commands of the tray menu (UI template screen 7; window entries follow in milestone 4).
/// Shows the Outlook health (red/yellow/green) and the vacation helper (ui spec).
/// </summary>
internal sealed partial class TrayViewModel : ObservableObject
{
    private readonly AutostartManager _autostart;
    private readonly PipeServer _server;
    private readonly ApprovalService _approvals;
    private readonly SettingsStore _settings;
    private readonly IAppShutdown _shutdown;
    private readonly UiDispatcher _ui;
    private readonly ManagerEnvironment _environment;
    private readonly OutlookHealthMonitor _health;
    private readonly VacationDeclineService _vacation;
    private readonly ILogger<TrayViewModel> _logger;

    public TrayViewModel(
        AutostartManager autostart,
        PipeServer server,
        ApprovalService approvals,
        SettingsStore settings,
        IAppShutdown shutdown,
        UiDispatcher ui,
        ManagerEnvironment environment,
        OutlookHealthMonitor health,
        VacationDeclineService vacation,
        ILogger<TrayViewModel> logger)
    {
        _autostart = autostart;
        _server = server;
        _approvals = approvals;
        _settings = settings;
        _shutdown = shutdown;
        _ui = ui;
        _environment = environment;
        _health = health;
        _vacation = vacation;
        _logger = logger;

        IsAutostartEnabled = ReadAutostart();
        IsReadOnly = settings.Current.ReadOnly;
        Refresh();
        server.SessionsChanged += (_, _) => _ui.Post(Refresh);
        approvals.PendingChanged += (_, _) => _ui.Post(Refresh);
        settings.Changed += (_, _) => _ui.Post(() =>
        {
            IsReadOnly = _settings.Current.ReadOnly;
            Refresh();
        });
        health.Changed += (_, _) => _ui.Post(Refresh);
        vacation.Changed += (_, _) => _ui.Post(Refresh);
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

    /// <summary>Red for every Outlook state but Ready, yellow for open approvals, green otherwise (ui spec).</summary>
    [ObservableProperty]
    public partial TrayColor Color { get; private set; } = TrayColor.Red;

    [ObservableProperty]
    public partial string VacationText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VacationDetail { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsVacationOn { get; private set; }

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
    private void ToggleVacation()
    {
        try
        {
            _vacation.SetEnabled(!IsVacationOn);
        }
        catch (IOException ex)
        {
            LogSettingsFailed(_logger, ex);
        }
    }

    /// <summary>"Vacation decline…" and "Recent declines": the page lists the last declines from the log.</summary>
    [RelayCommand]
    private void OpenVacation() => _ui.Post(() => VacationDeclineWindow.ShowSingle(() => new VacationDeclineViewModel(_settings, _vacation, _ui, _logger)));

    [RelayCommand]
    private void Exit() => _shutdown.Request();

    private void Refresh()
    {
        var pending = _approvals.PendingCount;
        HasPendingApprovals = pending > 0;
        PendingText = Strings.Pending(pending);
        var state = _health.State;
        Color = state is { } s ? OutlookHealth.Color(s, pending > 0) : TrayColor.Red;
        var clients = _server.ActiveSessions == 0 ? Strings.TrayStatusReady : Strings.Clients(_server.ActiveSessions);
        StatusText = state != AdapterState.Ready
            ? Strings.Health(state)
            : pending > 0 ? $"{Strings.StatusPending(pending)} · {clients}" : clients;

        var mode = _settings.Current.VacationDecline.EffectiveMode(_settings.Current.ReadOnly);
        IsVacationOn = _settings.Current.VacationDecline.Mode != VacationMode.Off;
        VacationText = Strings.TrayVacation(mode);
        var last = _vacation.LastScan is { } scan
            ? TimeZoneInfo.ConvertTime(scan, _vacation.Zone).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            : Strings.TrayVacationNever;
        VacationDetail = Strings.TrayVacationDetail(last, _vacation.DeclinedToday);
    }

    private bool ReadAutostart() => _autostart.GetState(_environment.ExecutablePath) == AutostartState.On;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Autostart could not be changed")]
    private static partial void LogAutostartFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Settings could not be saved")]
    private static partial void LogSettingsFailed(ILogger logger, Exception exception);
}
