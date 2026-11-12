using H.NotifyIcon;

namespace OutlookMcp.Manager.Tray;

/// <summary>Creates the tray icon from <c>TrayResources.xaml</c> and binds it to <see cref="TrayViewModel"/>.</summary>
internal sealed class TrayIconHost(App app, TrayViewModel viewModel) : IDisposable
{
    private TaskbarIcon? _icon;

    public void Show()
    {
        _icon = (TaskbarIcon)app.FindResource("TrayIcon");
        _icon.DataContext = viewModel;
        // No efficiency mode: Windows would throttle the process and slow down MCP answers.
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void Dispose() => _icon?.Dispose();
}
