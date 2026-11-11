using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace OutlookMcp.Core.Mcp;

/// <summary>
/// Identifies the MCP client of this server process from the first message that names it.
/// Works for both protocol eras: <c>initialize</c> (2024-11-05 … 2025-11-25) and the
/// per-request <c>_meta/io.modelcontextprotocol/clientInfo</c> of 2026-07-28 and later,
/// which current Claude Code versions use (no initialize, no ping).
/// </summary>
public sealed class ClientSession
{
    private Implementation? _client;

    /// <summary>Raised once, on the thread that processed the identifying message.</summary>
    public event EventHandler<Implementation>? Identified;

    /// <summary>The identified client, or <see langword="null"/> before the first identifying message.</summary>
    public Implementation? Client => Volatile.Read(ref _client);

    /// <summary>Inspects an incoming message. Called by the message filter for every message.</summary>
    public void Observe(JsonRpcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (Client is not null || Extract(message) is not { } info)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _client, info, null) is null)
        {
            Identified?.Invoke(this, info);
        }
    }

    internal static Implementation? Extract(JsonRpcMessage message)
    {
        if (message.Context?.ClientInfo is { Name.Length: > 0 } fromMeta)
        {
            return fromMeta;
        }

        if (message is JsonRpcRequest { Method: "initialize", Params: JsonObject parameters }
            && parameters["clientInfo"] is JsonObject clientInfo
            && GetString(clientInfo, "name") is { Length: > 0 } name)
        {
            return new Implementation { Name = name, Version = GetString(clientInfo, "version") ?? string.Empty };
        }

        return null;
    }

    private static string? GetString(JsonObject obj, string property) =>
        obj[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
