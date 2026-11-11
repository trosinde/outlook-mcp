using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using OutlookMcp.Manager.ViewModels;
using OutlookMcp.Manager.Views;

namespace OutlookMcp.Manager.Services;

/// <summary>Runs code on the UI thread. Abstracted so view models stay testable.</summary>
public interface IUiDispatcher
{
    void Post(Action action);
}

internal sealed class WpfUiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action) => dispatcher.BeginInvoke(action);
}

/// <summary>Opens the main window. Closing the window only hides it (R4).</summary>
public interface IWindowService
{
    void ShowMainWindow();
}

internal sealed class WindowService(IServiceProvider services) : IWindowService
{
    private MainWindow? _window;

    public void ShowMainWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow { DataContext = services.GetRequiredService<MainViewModel>() };
            _window.Closing += (_, e) =>
            {
                if (!AppLifetime.IsShuttingDown)
                {
                    e.Cancel = true;
                    _window.Hide();
                }
            };
        }

        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }
}

/// <summary>Ends the application (tray "Beenden").</summary>
public interface IAppLifetime
{
    void RequestShutdown();
}

internal sealed class AppLifetime(Application application) : IAppLifetime
{
    public static bool IsShuttingDown { get; private set; }

    public void RequestShutdown()
    {
        IsShuttingDown = true;
        application.Shutdown();
    }
}
