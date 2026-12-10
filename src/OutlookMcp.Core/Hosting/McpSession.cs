using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace OutlookMcp.Core.Hosting;

/// <summary>Runs one MCP session over a pair of streams, for example one named-pipe connection.</summary>
public sealed class McpSession(ToolRegistry registry, ILoggerFactory? loggerFactory = null, IServiceProvider? services = null)
{
    private readonly ILoggerFactory _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
    private readonly ConcurrentDictionary<McpServer, byte> _running = new();

    /// <summary>Raised on a thread-pool thread when a client connects, introduces itself or leaves.</summary>
    public event EventHandler? ClientsChanged;

    /// <summary>Names the connected clients sent in their handshake, sorted; "connecting" until they did (Overview page).</summary>
    public IReadOnlyList<string> ActiveClients =>
        [.. _running.Keys.Select(s => s.ClientInfo?.Name ?? "connecting").Order(StringComparer.OrdinalIgnoreCase)];

    public static string ServerVersion { get; } =
        typeof(McpSession).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    public McpServerOptions CreateOptions() => new()
    {
        ServerInfo = new Implementation { Name = ProductInfo.McpServerName, Version = ServerVersion },
        Capabilities = new ServerCapabilities { Tools = new ToolsCapability { ListChanged = true } },
        ToolCollection = registry.Tools,
    };

    /// <summary>Serves MCP until the client disconnects or <paramref name="cancellationToken"/> fires.</summary>
    public async Task RunAsync(Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var transport = new StreamServerTransport(input, output, ProductInfo.McpServerName, _loggerFactory);
        await using (transport.ConfigureAwait(false))
        {
            var server = McpServer.Create(transport, CreateOptions(), _loggerFactory, services);
            await using (server.ConfigureAwait(false))
            {
                _running[server] = 0;
                ClientsChanged?.Invoke(this, EventArgs.Empty);
                try
                {
                    await server.RunAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    _running.TryRemove(server, out _);
                    ClientsChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }
    }
}
