using System.Globalization;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

internal static class WriteHelpers
{
    public const int MaxRecipients = 100;

    public static List<string> Addresses(string[]? values, string parameter, bool required = false)
    {
        var list = (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (required && list.Count == 0)
        {
            throw OutlookException.Invalid($"{parameter} needs at least one address.");
        }

        return list.Count > MaxRecipients ? throw OutlookException.Invalid($"{parameter} allows at most {MaxRecipients} addresses.") : list;
    }

    public static List<string> Names(string[]? values) =>
        [.. (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];

    public static string RequireId(string? id) =>
        string.IsNullOrWhiteSpace(id) ? throw OutlookException.Invalid("id is required.") : id.Trim();

    public static FollowUp ParseFollowUp(string? due)
    {
        var value = (due ?? "no_date").Trim().ToLowerInvariant();
        return value switch
        {
            "today" => new FollowUp(FollowUpKind.Today),
            "tomorrow" => new FollowUp(FollowUpKind.Tomorrow),
            "this_week" => new FollowUp(FollowUpKind.ThisWeek),
            "next_week" => new FollowUp(FollowUpKind.NextWeek),
            "no_date" or "" => new FollowUp(FollowUpKind.NoDate),
            _ when DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                => new FollowUp(FollowUpKind.Date, date),
            _ => throw OutlookException.Invalid("due must be today, tomorrow, this_week, next_week, no_date or a date like 2026-11-20."),
        };
    }

    public static BusyStatus ParseBusy(string? value) => (value ?? "busy").Trim().ToLowerInvariant() switch
    {
        "free" => BusyStatus.Free,
        "tentative" => BusyStatus.Tentative,
        "busy" or "" => BusyStatus.Busy,
        "out_of_office" => BusyStatus.OutOfOffice,
        "working_elsewhere" => BusyStatus.WorkingElsewhere,
        _ => throw OutlookException.Invalid("busy_status must be free, tentative, busy, out_of_office or working_elsewhere."),
    };
}
