using System.Reflection;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Hosting;

namespace OutlookMcp.Core.Tools;

/// <summary>Builds the tools the active adapter can do and puts them into the shared registry.</summary>
public static class ToolCatalog
{
    public static IReadOnlyList<string> ReadToolNames { get; } =
    [
        "outlook_mail_list_accounts",
        "outlook_mail_list",
        "outlook_mail_list_categories",
        "outlook_mail_get",
        "outlook_calendar_list",
        "outlook_calendar_get",
        "outlook_calendar_check_availability",
        "outlook_calendar_suggest_alternative",
    ];

    public static IReadOnlyList<McpServerTool> Create(ToolEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(env);
        object[] targets = [new MailReadTools(env), new CalendarReadTools(env)];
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

    /// <summary>Replaces the registry content in one step, so clients get a single list_changed.</summary>
    public static void Publish(ToolRegistry registry, IEnumerable<McpServerTool> tools)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(tools);
        using (registry.Tools.DeferChangedEvents())
        {
            registry.Tools.Clear();
            foreach (var tool in tools)
            {
                registry.Tools.Add(tool);
            }
        }
    }
}
