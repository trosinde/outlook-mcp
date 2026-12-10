using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Vacation;

/// <summary>Decides whether an own appointment is a vacation entry (design D2): any rule matches.</summary>
public static class VacationRuleMatcher
{
    public static bool Matches(VacationRule rule, CalendarItemSummary item, string? body)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(item);
        var value = rule.Value?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        if (rule.AllDayOnly && !item.AllDay)
        {
            return false;
        }

        if (rule.OutOfOfficeOnly && item.BusyStatus != BusyStatus.OutOfOffice)
        {
            return false;
        }

        return rule.Kind switch
        {
            VacationRuleKind.Category => item.Categories.Any(c => string.Equals(c.Trim(), value, StringComparison.OrdinalIgnoreCase)),
            VacationRuleKind.Tag => (item.Subject ?? string.Empty).Contains(value, StringComparison.OrdinalIgnoreCase)
                || (body ?? string.Empty).Contains(value, StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    public static VacationRule? FirstMatch(IEnumerable<VacationRule> rules, CalendarItemSummary item, string? body)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.FirstOrDefault(r => Matches(r, item, body));
    }

    /// <summary>True when a tag rule exists: only then the body of own appointments has to be read.</summary>
    public static bool NeedsBody(IEnumerable<VacationRule> rules) =>
        rules.Any(r => r.Kind == VacationRuleKind.Tag && !string.IsNullOrWhiteSpace(r.Value));

    /// <summary>Short label for the page and the approval pop-up, e.g. "Category Ferien".</summary>
    public static string Describe(VacationRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return (rule.Kind == VacationRuleKind.Category ? "Category " : "Tag ") + rule.Value.Trim();
    }
}
