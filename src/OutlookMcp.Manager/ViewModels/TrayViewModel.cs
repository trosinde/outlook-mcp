using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Ipc;
using OutlookMcp.Manager.Services;

namespace OutlookMcp.Manager.ViewModels;

/// <summary>Tray icon and tray menu. Full menu (Nur lesen, Freigaben, …) follows in milestone 4.</summary>
public sealed partial class TrayViewModel : ObservableObject
{
    private readonly IWindowService _windows;
    private readonly IAppLifetime _lifetime;
    private readonly ConnectedClients _clients;

    [ObservableProperty]
    private string _toolTip = string.Empty;

    public TrayViewModel(IWindowService windows, IAppLifetime lifetime, ConnectedClients clients, IUiDispatcher dispatcher)
    {
        _windows = windows;
        _lifetime = lifetime;
        _clients = clients;
        UpdateToolTip();
        _clients.Changed += (_, _) => dispatcher.Post(UpdateToolTip);
    }

    [RelayCommand]
    private void OpenWindow() => _windows.ShowMainWindow();

    [RelayCommand]
    private void Exit() => _lifetime.RequestShutdown();

    private void UpdateToolTip()
    {
        var title = Application.Current?.TryFindResource("App.Title") as string ?? "Outlook MCP Manager";
        var format = Application.Current?.TryFindResource("Tray.StatusFormat") as string ?? "{0}";
        ToolTip = $"{title} · {string.Format(CultureInfo.CurrentCulture, format, _clients.Current.Count)}";
    }
}
