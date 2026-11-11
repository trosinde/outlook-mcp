using System.Diagnostics.CodeAnalysis;
using System.Security.Principal;
using System.Windows;
using H.NotifyIcon;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Ipc;
using OutlookMcp.Manager.Services;
using OutlookMcp.Manager.ViewModels;
using Serilog;

namespace OutlookMcp.Manager;

/// <summary>Composition root: single instance, generic host, tray icon.</summary>
[SuppressMessage("Design", "CA1001", Justification = "WPF owns the Application lifetime; resources are released in OnExit.")]
public partial class App : Application
{
    private Mutex? _instanceMutex;
    private IHost? _host;
    private TaskbarIcon? _trayIcon;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "unknown";
        _instanceMutex = new Mutex(initiallyOwned: true, $@"Local\OutlookMcpManager-{sid}", out var isFirstInstance);
        if (!isFirstInstance)
        {
            // One manager per user (spec section 3). Bringing the first window to front follows in milestone 4.
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        var paths = AppPaths.ForCurrentUser();
        Log.Logger = ManagerLogging.Create(paths.LogDirectory);

        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Services.AddSerilog();
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(new PipeName(PipeNames.ForUser(sid)));
        builder.Services.AddSingleton<ConnectedClients>();
        builder.Services.AddSingleton<IUiDispatcher>(new WpfUiDispatcher(Dispatcher));
        builder.Services.AddSingleton<IWindowService, WindowService>();
        builder.Services.AddSingleton<IAppLifetime>(new AppLifetime(this));
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<TrayViewModel>();
        builder.Services.AddHostedService<PipeServerService>();
        _host = builder.Build();

        await _host.StartAsync().ConfigureAwait(true);
        Log.Information("Manager started (pid {Pid})", Environment.ProcessId);

        _trayIcon = (TaskbarIcon)FindResource("TrayIcon");
        _trayIcon.DataContext = _host.Services.GetRequiredService<TrayViewModel>();
        _trayIcon.ForceCreate(enablesEfficiencyMode: false);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
            _host.Dispose();
        }

        Log.Information("Manager stopped");
        await Log.CloseAndFlushAsync().ConfigureAwait(true);
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
