using System.Globalization;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Text;

/// <summary>
/// ISO 8601 input (spec section 4). A value without offset is local time of the given zone;
/// a date alone means midnight local time.
/// </summary>
public static class DateInput
{
    private static readonly string[] LocalFormats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd HH:mm:ss",
    ];

    private static readonly string[] OffsetFormats =
    [
        "yyyy-MM-ddTHH:mmzzz",
        "yyyy-MM-ddTHH:mm:sszzz",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz",
        "yyyy-MM-ddTHH:mmK",
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
    ];

    public static DateTimeOffset? ParseOptional(string? value, TimeZoneInfo zone, string parameter) =>
        string.IsNullOrWhiteSpace(value) ? null : Parse(value, zone, parameter);

    public static DateTimeOffset Parse(string value, TimeZoneInfo zone, string parameter)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(zone);
        var text = value.Trim();

        if (DateTimeOffset.TryParseExact(text, OffsetFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var withOffset)
            && (text.EndsWith('Z') || text.EndsWith('z') || HasOffset(text)))
        {
            return withOffset;
        }

        if (DateTime.TryParseExact(text, LocalFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            if (zone.IsInvalidTime(local))
            {
                throw OutlookException.Invalid($"{parameter}: {text} does not exist in {TimeZones.Name(zone)} (clock change).");
            }

            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        throw OutlookException.Invalid($"{parameter}: '{text}' is not an ISO 8601 date, e.g. 2026-11-12T09:00 or 2026-11-12T09:00+01:00.");
    }

    private static bool HasOffset(string text) =>
        text.Length > 6 && (text[^6] == '+' || text[^6] == '-') && text[^3] == ':';
}

public static class TimeZones
{
    /// <summary>IANA name when known (Europe/Berlin), otherwise the Windows id.</summary>
    public static string Name(TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (zone.HasIanaId)
        {
            return zone.Id;
        }

        return TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : zone.Id;
    }
}
