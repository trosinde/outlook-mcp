using System.Text.RegularExpressions;

namespace OutlookMcp.Outlook;

/// <summary>
/// Opaque ids of the COM adapter: o1:&lt;StoreID&gt;:&lt;EntryID&gt;[:&lt;occurrence start UTC ticks&gt;] and s1:&lt;StoreID&gt;.
/// Only this adapter reads them (spec section 4).
/// </summary>
internal static partial class OutlookIds
{
    public static string Account(string storeId) => "s1:" + storeId;

    public static string? StoreOfAccount(string? accountId) =>
        accountId is not null && accountId.StartsWith("s1:", StringComparison.Ordinal) && Hex().IsMatch(accountId[3..]) ? accountId[3..] : null;

    public static string Item(string storeId, string entryId, DateTime? occurrenceStartUtc = null) =>
        occurrenceStartUtc is { } start ? $"o1:{storeId}:{entryId}:{start.Ticks}" : $"o1:{storeId}:{entryId}";

    public static bool TryParseItem(string? id, out string storeId, out string entryId, out DateTime? occurrenceStartUtc)
    {
        storeId = entryId = string.Empty;
        occurrenceStartUtc = null;
        var parts = (id ?? string.Empty).Split(':');
        if (parts.Length is < 3 or > 4 || parts[0] != "o1" || !Hex().IsMatch(parts[1]) || !Hex().IsMatch(parts[2]))
        {
            return false;
        }

        if (parts.Length == 4)
        {
            if (!long.TryParse(parts[3], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var ticks)
                || ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            {
                return false;
            }

            occurrenceStartUtc = new DateTime(ticks, DateTimeKind.Utc);
        }

        (storeId, entryId) = (parts[1], parts[2]);
        return true;
    }

    [GeneratedRegex("^[0-9A-Fa-f]{2,}$")]
    private static partial Regex Hex();
}
