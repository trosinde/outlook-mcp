using System.IO;
using System.Runtime.Loader;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Manager.Hosting;

/// <summary>The adapter the Manager works with; null until loaded or when loading failed.</summary>
internal interface IAdapterSource
{
    IOutlookAdapter? Adapter { get; }
}

/// <summary>Fixed adapter, for the screenshot tool.</summary>
internal sealed class FixedAdapterSource(IOutlookAdapter adapter) : IAdapterSource
{
    public IOutlookAdapter? Adapter { get; } = adapter;
}

/// <summary>
/// Loads the adapter by name from the manager's folder and publishes the tools it supports and the rights allow
/// (decision 0009). Every tool is wrapped by the gate. Rights changes re-publish, so clients get list_changed.
/// </summary>
internal sealed partial class AdapterHost(
    ToolRegistry registry,
    SettingsStore settings,
    PolicyEngine policy,
    IApprovalService approvals,
    IAuditLog audit,
    ILoggerFactory loggerFactory,
    ILogger<AdapterHost> logger) : IHostedService, IAdapterSource, IAsyncDisposable
{
    private IOutlookAdapter? _adapter;
    private IReadOnlyList<McpServerTool> _tools = [];

    public IOutlookAdapter? Adapter => _adapter;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var requested = Environment.GetEnvironmentVariable(AdapterSelection.EnvironmentVariable) ?? settings.Current.Adapter;
        var (name, unknown) = AdapterSelection.Choose(requested);
        if (unknown)
        {
            LogUnknownAdapter(logger, name);
        }

        try
        {
            _adapter = Load(name, AppContext.BaseDirectory, new AdapterContext(loggerFactory, TimeProvider.System));
            var env = new ToolEnvironment(
                _adapter, TimeZoneInfo.Local, TimeProvider.System, new SettingsAccountVisibility(() => settings.Current),
                () => settings.Current.AllowedAttachmentFolders);
            var gate = new ToolGate(env, policy, approvals, audit, () => settings.Current, loggerFactory.CreateLogger<ToolGate>());
            _tools = ToolCatalog.Create(env, gate);
            Publish();
            settings.Changed += (_, _) => Publish();
            LogAdapterLoaded(logger, _adapter.Name, _tools.Count);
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

    /// <summary>Only offered tools (not blocked, not hidden by read-only) reach the clients (spec section 5).</summary>
    private void Publish()
    {
        ToolCatalog.Publish(registry, _tools, policy);
        LogPublished(logger, registry.Tools.Count, settings.Current.ReadOnly);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Adapter {Adapter} loaded, {Count} tools available")]
    private static partial void LogAdapterLoaded(ILogger logger, string adapter, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} tools offered (read-only: {ReadOnly})")]
    private static partial void LogPublished(ILogger logger, int count, bool readOnly);

    [LoggerMessage(Level = LogLevel.Error, Message = "Adapter {Adapter} could not be loaded; no tools offered")]
    private static partial void LogAdapterFailed(ILogger logger, Exception exception, string adapter);
}
