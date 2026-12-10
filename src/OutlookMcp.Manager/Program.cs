using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Shell;
using OutlookMcp.Manager.Tray;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Velopack;

namespace OutlookMcp.Manager;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack must run first: during install, update and uninstall it starts the exe with its own arguments,
        // runs the hook and exits before anything else happens (same as the other MCP servers).
        // Autostart stays off after install (spec: only when chosen); uninstall removes the entry of this copy.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
                new AutostartManager(new RegistryAutostartStore()).DisableIfPointsTo(Environment.ProcessPath!))
            .SetArgs(args)
            .Run();

        var sid = CurrentUser.Sid();
        var instance = InstanceName.FromEnvironment();

        // One manager per user (spec section 3). A second start just leaves; the bridge then uses the first.
        using var singleInstance = new Mutex(initiallyOwned: true, UserScope.ManagerMutexName(sid, instance), out var isFirst);
        if (!isFirst && args.Contains(ProductInfo.RestartSwitch, StringComparer.OrdinalIgnoreCase))
        {
            // Tray "Restart": wait until the old manager has released the mutex.
            isFirst = WaitForPrevious(singleInstance);
        }

        if (!isFirst)
        {
            return 0;
        }

        var paths = AppPaths.ForCurrentUser(instance);
        var migrated = LegacyDataMigration.Run(paths, LegacyDataMigration.LegacyDirectoryFor(instance));
        Log.Logger = ManagerLogging.Create(paths);
        try
        {
            Log.Information("Manager {Version} starting ({Reason})", McpSession.ServerVersion, StartReason(args));
            if (migrated)
            {
                Log.Information("Audit data and logs moved to {Folder}", paths.DataDirectory);
            }

            var app = new App();
            app.InitializeComponent();
            app.DispatcherUnhandledException += (_, e) => Log.Fatal(e.Exception, "Unhandled exception on the UI thread");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception");

            using var host = ManagerHost.Build(app, sid, instance, paths);
            host.Start();
            using var tray = host.Services.GetRequiredService<TrayIconHost>();
            tray.Show();

            // First start: no wizard, the window opens on MCP clients with the welcome banner (ui spec).
            // Test instances (process tests) start without window so dialogs stay in front.
            if (instance is null && host.Services.GetRequiredService<ManagerEnvironment>().FirstStart)
            {
                host.Services.GetRequiredService<IWindowService>().Show(PageKey.Clients);
            }

            app.Run();

            Log.Information("Manager stopping");
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Manager stopped unexpectedly");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
            singleInstance.ReleaseMutex();
        }
    }

    private static bool WaitForPrevious(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(TimeSpan.FromSeconds(30));
        }
        catch (AbandonedMutexException)
        {
            return true; // the old manager ended without releasing; the mutex is ours now
        }
    }

    private static string StartReason(string[] args) =>
        args.Contains(ProductInfo.AutostartSwitch, StringComparer.OrdinalIgnoreCase) ? "autostart"
        : args.Contains(ProductInfo.FromBridgeSwitch, StringComparer.OrdinalIgnoreCase) ? "started by bridge"
        : args.Contains(ProductInfo.RestartSwitch, StringComparer.OrdinalIgnoreCase) ? "restart"
        : "started by user";
}
