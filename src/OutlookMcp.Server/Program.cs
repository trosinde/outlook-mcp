using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Mcp;
using OutlookMcp.Server;
using Serilog;

// stdout belongs to the MCP protocol. Anything that writes to Console.Out (our code or a library)
// goes to stderr instead. The stdio transport writes to the raw stdout handle, not to Console.Out.
var protocolOut = Console.Out;
Console.SetOut(Console.Error);

var options = CommandLine.Parse(args);
var version = typeof(CommandLine).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

switch (options.Mode)
{
    case CommandMode.Version:
        protocolOut.WriteLine(version);
        return 0;
    case CommandMode.Help:
        Console.Error.WriteLine(CommandLine.Usage);
        return 0;
    case CommandMode.Invalid:
        Console.Error.WriteLine(CommandLine.Usage);
        return 2;
}

var paths = AppPaths.ForCurrentUser();
Log.Logger = ServerLogging.Create(paths.LogDirectory);

try
{
    // Empty builder: no console logger, no appsettings, nothing that could write to stdout.
    var builder = Host.CreateEmptyApplicationBuilder(settings: null);
    builder.Services.AddSerilog();
    builder.Services.AddSingleton(paths);
    builder.Services.AddSingleton(new ServerVersion(version));
    builder.Services.AddSingleton<IManagerLauncher, ManagerLauncher>();
    builder.Services.AddSingleton<ManagerLink>();
    // Registered before the MCP transport so it subscribes before the first message arrives.
    builder.Services.AddHostedService<ClientHelloService>();
    builder.Services.AddOutlookMcpServer(version).WithStdioServerTransport();

    using var host = builder.Build();
    Log.Information("OutlookMcp {Version} started (pid {Pid})", version, Environment.ProcessId);
    await host.RunAsync().ConfigureAwait(false);
    Log.Information("OutlookMcp stopped: client closed stdin");
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "OutlookMcp terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync().ConfigureAwait(false);
}
