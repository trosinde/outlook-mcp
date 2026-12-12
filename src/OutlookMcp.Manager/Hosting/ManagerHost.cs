using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OutlookMcp.Core;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Clients;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Tools;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Pages;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Shell;
using OutlookMcp.Manager.Tray;
using OutlookMcp.Manager.Vacation;
using OutlookMcp.Core.Vacation;
using Serilog;

namespace OutlookMcp.Manager.Hosting;

/// <summary>Composition root of the manager.</summary>
internal static class ManagerHost
{
    public static IHost Build(App app, string userSid, string? instance, AppPaths paths)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Services.AddSerilog(Log.Logger);

        builder.Services.AddSingleton(app);
        builder.Services.AddSingleton(new UiDispatcher(app.Dispatcher));
        builder.Services.AddSingleton<IAppShutdown, AppShutdown>();
        var firstStart = !File.Exists(paths.SettingsFile);
        var environment = new ManagerEnvironment(
            Environment.ProcessPath ?? throw new InvalidOperationException("Process path unknown."), firstStart);
        builder.Services.AddSingleton(environment);
        builder.Services.AddSingleton(paths);

        var settings = new SettingsStore(paths.SettingsFile, TimeProvider.System);
        settings.Load();
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new PolicyEngine(() => settings.Current));
        builder.Services.AddSingleton(new SqliteAuditLog(paths.AuditDatabase));
        builder.Services.AddSingleton<IAuditLog>(sp => sp.GetRequiredService<SqliteAuditLog>());
        builder.Services.AddSingleton(new SqliteVacationHandledStore(paths.AuditDatabase));
        builder.Services.AddSingleton<ToastNotifier>();
        builder.Services.AddSingleton<ApprovalService>();
        builder.Services.AddSingleton<IApprovalService>(sp => sp.GetRequiredService<ApprovalService>());
        builder.Services.AddHostedService<Maintenance>();

        builder.Services.AddSingleton<ToolRegistry>();
        builder.Services.AddSingleton(sp => new McpSession(
            sp.GetRequiredService<ToolRegistry>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>(),
            sp));
        builder.Services.AddSingleton(new PipeServerSettings(UserScope.PipeName(userSid, instance), userSid));
        builder.Services.AddSingleton<AdapterHost>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<AdapterHost>());
        builder.Services.AddSingleton<IAdapterSource>(sp => sp.GetRequiredService<AdapterHost>());
        builder.Services.AddSingleton<PipeServer>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<PipeServer>());

        // After AdapterHost: both use the adapter it loads at start.
        builder.Services.AddSingleton<OutlookHealthMonitor>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<OutlookHealthMonitor>());
        builder.Services.AddSingleton<VacationDeclineService>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<VacationDeclineService>());

        builder.Services.AddSingleton<IAutostartStore>(new RegistryAutostartStore());
        builder.Services.AddSingleton(sp => new AutostartManager(sp.GetRequiredService<IAutostartStore>()));

        builder.Services.AddSingleton(new ClientSetupService(new ClientEnvironment(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            environment.BridgeExePath)));
        builder.Services.AddSingleton(_ => UpdateService.Create());
        builder.Services.AddHostedService<UpdateCheck>();

        builder.Services.AddSingleton<OverviewViewModel>();
        builder.Services.AddSingleton<AccountsViewModel>();
        builder.Services.AddSingleton(sp => new ClientsViewModel(
            sp.GetRequiredService<ClientSetupService>(),
            environment,
            sp.GetRequiredService<UpdateService>().IsInstalled));
        builder.Services.AddSingleton<PermissionsViewModel>();
        builder.Services.AddSingleton<LogViewModel>();
        builder.Services.AddSingleton(sp => new VacationDeclineViewModel(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<VacationDeclineService>(),
            sp.GetRequiredService<UiDispatcher>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<VacationDeclineViewModel>>()));
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<WindowService>();
        builder.Services.AddSingleton<IWindowService>(sp => sp.GetRequiredService<WindowService>());

        builder.Services.AddSingleton<TrayViewModel>();
        builder.Services.AddSingleton<TrayIconHost>();

        return builder.Build();
    }
}

/// <summary>Facts about the running manager.</summary>
/// <param name="ExecutablePath">Actual path of OutlookMcpManager.exe; autostart and client entries point here (spec section 8).</param>
/// <param name="FirstStart">No settings file existed before this start (deployment spec: first start).</param>
internal sealed record ManagerEnvironment(string ExecutablePath, bool FirstStart = false)
{
    public string Directory => Path.GetDirectoryName(ExecutablePath) ?? AppContext.BaseDirectory;

    /// <summary>OutlookMcp.exe next to the manager; MCP clients start this one.</summary>
    public string BridgeExePath => Path.Combine(Directory, ProductInfo.BridgeExeName);
}
