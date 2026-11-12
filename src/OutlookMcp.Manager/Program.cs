using OutlookMcp.Core;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Tray;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace OutlookMcp.Manager;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var sid = CurrentUser.Sid();
        var instance = InstanceName.FromEnvironment();

        // One manager per user (spec section 3). A second start just leaves; the bridge then uses the first.
        using var singleInstance = new Mutex(initiallyOwned: true, UserScope.ManagerMutexName(sid, instance), out var isFirst);
        if (!isFirst)
        {
            return 0;
        }

        var paths = AppPaths.ForCurrentUser(instance);
        Log.Logger = ManagerLogging.Create(paths);
        try
        {
            Log.Information("Manager {Version} starting ({Reason})", McpSession.ServerVersion, StartReason(args));

            var app = new App();
            app.InitializeComponent();
            app.DispatcherUnhandledException += (_, e) => Log.Fatal(e.Exception, "Unhandled exception on the UI thread");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception");

            using var host = ManagerHost.Build(app, sid, instance, paths);
            host.Start();
            using var tray = host.Services.GetRequiredService<TrayIconHost>();
            tray.Show();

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

    private static string StartReason(string[] args) =>
        args.Contains(ProductInfo.AutostartSwitch, StringComparer.OrdinalIgnoreCase) ? "autostart"
        : args.Contains(ProductInfo.FromBridgeSwitch, StringComparer.OrdinalIgnoreCase) ? "started by bridge"
        : "started by user";
}
