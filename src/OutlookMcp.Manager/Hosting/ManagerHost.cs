using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Tray;
using Serilog;

namespace OutlookMcp.Manager.Hosting;

/// <summary>Composition root of the manager.</summary>
internal static class ManagerHost
{
    public static IHost Build(App app, string userSid, string? instance)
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
        builder.Services.AddSingleton(new ManagerEnvironment(
            Environment.ProcessPath ?? throw new InvalidOperationException("Process path unknown.")));

        builder.Services.AddSingleton<ToolRegistry>();
        builder.Services.AddSingleton(sp => new McpSession(
            sp.GetRequiredService<ToolRegistry>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>(),
            sp));
        builder.Services.AddSingleton(new PipeServerSettings(UserScope.PipeName(userSid, instance), userSid));
        builder.Services.AddSingleton<AdapterHost>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<AdapterHost>());
        builder.Services.AddSingleton<PipeServer>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<PipeServer>());

        builder.Services.AddSingleton<IAutostartStore>(new RegistryAutostartStore());
        builder.Services.AddSingleton(sp => new AutostartManager(sp.GetRequiredService<IAutostartStore>()));

        builder.Services.AddSingleton<TrayViewModel>();
        builder.Services.AddSingleton<TrayIconHost>();

        return builder.Build();
    }
}

/// <summary>Facts about the running manager.</summary>
/// <param name="ExecutablePath">Actual path of OutlookMcpManager.exe; autostart and client entries point here (spec section 8).</param>
internal sealed record ManagerEnvironment(string ExecutablePath);
