using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Tray;

/// <summary>State and commands of the tray menu (milestone 1 subset of the UI template's screen 7).</summary>
internal sealed partial class TrayViewModel : ObservableObject
{
    private readonly AutostartManager _autostart;
    private readonly PipeServer _server;
    private readonly IAppShutdown _shutdown;
    private readonly UiDispatcher _ui;
    private readonly ManagerEnvironment _environment;
    private readonly ILogger<TrayViewModel> _logger;

    public TrayViewModel(
        AutostartManager autostart,
        PipeServer server,
        IAppShutdown shutdown,
        UiDispatcher ui,
        ManagerEnvironment environment,
        ILogger<TrayViewModel> logger)
    {
        _autostart = autostart;
        _server = server;
        _shutdown = shutdown;
        _ui = ui;
        _environment = environment;
        _logger = logger;

        IsAutostartEnabled = ReadAutostart();
        StatusText = Status(server.ActiveSessions);
        server.SessionsChanged += (_, _) => _ui.Post(() => StatusText = Status(_server.ActiveSessions));
    }

    /// <summary>Shown as checked only when the Run entry points at this very exe (decision 0007).</summary>
    [ObservableProperty]
    public partial bool IsAutostartEnabled { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTip))]
    public partial string StatusText { get; private set; }

    public string ToolTip => $"{ProductInfo.DisplayName} – {StatusText}";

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
    private void Exit() => _shutdown.Request();

    private bool ReadAutostart() => _autostart.GetState(_environment.ExecutablePath) == AutostartState.On;

    private static string Status(int sessions) => sessions == 0 ? Strings.TrayStatusReady : Strings.Clients(sessions);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Autostart could not be changed")]
    private static partial void LogAutostartFailed(ILogger logger, Exception exception);
}
