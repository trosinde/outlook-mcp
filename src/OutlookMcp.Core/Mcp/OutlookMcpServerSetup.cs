using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace OutlookMcp.Core.Mcp;

/// <summary>
/// Central MCP server configuration. Lives in Core so the whole MCP flow can be tested
/// without Windows (R11); the executable only adds the stdio transport.
/// </summary>
public static class OutlookMcpServerSetup
{
    /// <summary>Server name reported in <c>initialize</c>. Also the default client config key.</summary>
    public const string ServerName = "outlook";

    /// <summary>Human readable title reported in <c>initialize</c>.</summary>
    public const string ServerTitle = "Outlook MCP Server";

    /// <summary>Instructions sent to the client during the handshake.</summary>
    public const string Instructions =
        "Access to the user's classic Outlook (mail and calendar) on this Windows machine. " +
        "Sending, replying, deleting and notifying other people may require the user's approval in the tray app.";

    /// <summary>Registers the MCP server with the Outlook MCP defaults.</summary>
    public static IMcpServerBuilder AddOutlookMcpServer(this IServiceCollection services, string version)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ClientSession>();
        return services
            .AddMcpServer(options => Configure(options, version))
            .WithMessageFilters(filters => filters.AddIncomingFilter(next => async (context, cancellationToken) =>
            {
                context.Services?.GetService<ClientSession>()?.Observe(context.JsonRpcMessage);
                await next(context, cancellationToken).ConfigureAwait(false);
            }));
    }

    /// <summary>Applies server identity and capabilities to <paramref name="options"/>.</summary>
    public static void Configure(McpServerOptions options, string version)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        options.ServerInfo = new Implementation
        {
            Name = ServerName,
            Title = ServerTitle,
            Version = version,
        };
        options.ServerInstructions = Instructions;
        options.Capabilities ??= new ServerCapabilities();
        // Tool permissions can change at runtime (settings, "Nur lesen"), so the list is announced as changeable.
        options.Capabilities.Tools = new ToolsCapability { ListChanged = true };
        // Milestone 1 ships no tools yet; an empty collection still answers tools/list.
        options.ToolCollection ??= [];
    }
}
