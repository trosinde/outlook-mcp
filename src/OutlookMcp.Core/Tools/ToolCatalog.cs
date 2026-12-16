using System.Reflection;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Hosting;

namespace OutlookMcp.Core.Tools;

/// <summary>Builds the tools the active adapter can do and puts them into the shared registry.</summary>
public static class ToolCatalog
{
    /// <summary>Tools that change nothing in Outlook; the ones still offered in read-only mode.</summary>
    public static IReadOnlyList<string> ReadToolNames { get; } =
    [
        "outlook_mail_list_accounts",
        "outlook_mail_list",
        "outlook_mail_list_categories",
        "outlook_mail_get",
        Policy.ToolInfos.SaveAttachments, // changes nothing in Outlook, so read-only keeps it
        "outlook_calendar_list",
        "outlook_calendar_get",
        "outlook_calendar_check_availability",
        "outlook_calendar_suggest_alternative",
    ];

    public static IReadOnlyList<string> AllToolNames { get; } = [.. Policy.ToolInfos.All.Select(t => t.Name)];

    /// <summary>All tools the adapter can do, each wrapped by the gate.</summary>
    public static IReadOnlyList<McpServerTool> Create(ToolEnvironment env, ToolGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        return [.. Create(env).Select(t => (McpServerTool)new GatedTool(t, gate))];
    }

    /// <summary>The raw tools without gate. Only for tests of the tool code itself.</summary>
    public static IReadOnlyList<McpServerTool> Create(ToolEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(env);
        object[] targets = [new MailReadTools(env), new MailAttachmentTools(env), new CalendarReadTools(env), new MailWriteTools(env), new CalendarWriteTools(env)];
        var tools = new List<McpServerTool>();
        foreach (var target in targets)
        {
            foreach (var method in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                var tool = method.GetCustomAttribute<McpServerToolAttribute>();
                var needs = method.GetCustomAttribute<RequiresCapabilityAttribute>();
                if (tool is null || needs is null || !env.Adapter.Capabilities.HasFlag(needs.Capability))
                {
                    continue;
                }

                tools.Add(McpServerTool.Create(method, target, new McpServerToolCreateOptions { Name = tool.Name }));
            }
        }

        return tools;
    }

    /// <summary>
    /// Replaces the registry content in one step, so clients get a single list_changed. With a policy,
    /// blocked tools are left out (spec section 5: they are not offered at all).
    /// </summary>
    public static void Publish(ToolRegistry registry, IEnumerable<McpServerTool> tools, Policy.PolicyEngine? policy = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(tools);
        var offered = tools.Where(t => policy is null || policy.IsOffered(t.ProtocolTool.Name)).ToList();
        var current = registry.Tools.Select(t => t.ProtocolTool.Name).Order(StringComparer.Ordinal);
        if (current.SequenceEqual(offered.Select(t => t.ProtocolTool.Name).Order(StringComparer.Ordinal)))
        {
            return; // nothing changed: no list_changed
        }

        using (registry.Tools.DeferChangedEvents())
        {
            registry.Tools.Clear();
            foreach (var tool in offered)
            {
                registry.Tools.Add(tool);
            }
        }
    }
}
