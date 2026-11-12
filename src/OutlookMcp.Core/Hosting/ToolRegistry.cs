using ModelContextProtocol.Server;

namespace OutlookMcp.Core.Hosting;

/// <summary>
/// The one tool list shared by every client session. Adding or removing a tool here makes the
/// SDK send <c>notifications/tools/list_changed</c> to all connected clients (spec section 5).
/// Milestone 1 registers no tools.
/// </summary>
public sealed class ToolRegistry
{
    public McpServerPrimitiveCollection<McpServerTool> Tools { get; } = new();
}
