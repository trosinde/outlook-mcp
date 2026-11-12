using System.IO;
using System.Runtime.Loader;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Manager.Hosting;

/// <summary>
/// Loads the adapter by name from the manager's folder and publishes the tools it supports (decision 0009).
/// The manager has no compile-time reference to any adapter (spec section 3).
/// </summary>
internal sealed partial class AdapterHost(ToolRegistry registry, ILoggerFactory loggerFactory, ILogger<AdapterHost> logger) : IHostedService, IAsyncDisposable
{
    private IOutlookAdapter? _adapter;

    public IOutlookAdapter? Adapter => _adapter;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var (name, unknown) = AdapterSelection.Choose(Environment.GetEnvironmentVariable(AdapterSelection.EnvironmentVariable));
        if (unknown)
        {
            LogUnknownAdapter(logger, name);
        }

        try
        {
            _adapter = Load(name, AppContext.BaseDirectory, new AdapterContext(loggerFactory, TimeProvider.System));
            var env = new ToolEnvironment(_adapter, TimeZoneInfo.Local, TimeProvider.System, new AccountVisibility());
            var tools = ToolCatalog.Create(env);
            ToolCatalog.Publish(registry, tools);
            LogAdapterLoaded(logger, _adapter.Name, tools.Count);
        }
        catch (Exception ex) when (ex is FileNotFoundException or BadImageFormatException or InvalidOperationException or FileLoadException)
        {
            // The server keeps answering MCP; clients just see no tools.
            LogAdapterFailed(logger, ex, name);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_adapter is not null)
        {
            await _adapter.DisposeAsync().ConfigureAwait(false);
        }
    }

    internal static IOutlookAdapter Load(string name, string directory, AdapterContext context)
    {
        var path = Path.Combine(directory, AdapterSelection.Assemblies[name]);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Adapter '{name}' not found.", path);
        }

        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        var factory = assembly.GetExportedTypes()
            .SingleOrDefault(t => typeof(IOutlookAdapterFactory).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false })
            ?? throw new InvalidOperationException($"{Path.GetFileName(path)} has no {nameof(IOutlookAdapterFactory)}.");
        return ((IOutlookAdapterFactory)Activator.CreateInstance(factory)!).Create(context);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unknown adapter requested; using {Adapter}")]
    private static partial void LogUnknownAdapter(ILogger logger, string adapter);

    [LoggerMessage(Level = LogLevel.Information, Message = "Adapter {Adapter} loaded, {Count} tools offered")]
    private static partial void LogAdapterLoaded(ILogger logger, string adapter, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Adapter {Adapter} could not be loaded; no tools offered")]
    private static partial void LogAdapterFailed(ILogger logger, Exception exception, string adapter);
}
