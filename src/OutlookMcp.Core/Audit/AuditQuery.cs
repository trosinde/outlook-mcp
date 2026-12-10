using System.Globalization;
using System.Text;

namespace OutlookMcp.Core.Audit;

/// <summary>Result filter of the Log page.</summary>
public enum AuditOutcome
{
    All,
    Ok,
    Errors,
    Denied,
}

/// <summary>Filter of the Log page; null or empty parts match everything.</summary>
public sealed record AuditFilter(
    string? Text = null,
    string? Tool = null,
    string? Client = null,
    AuditOutcome Outcome = AuditOutcome.All,
    DateTimeOffset? Since = null);

/// <summary>Key figures of the Overview page.</summary>
public sealed record AuditFigures(int CallsToday, int Errors24Hours);

/// <summary>Filtering, figures and CSV for the audit entries (design D4 of add-main-window). Pure functions.</summary>
public static class AuditQuery
{
    public const string Ok = "ok";

    public static bool IsDenied(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Approval is ApprovalSource.DeniedByPolicy or ApprovalSource.DeniedByUser or ApprovalSource.TimedOut;
    }

    /// <summary>A call that ran and failed; denials are not errors.</summary>
    public static bool IsError(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return !IsDenied(entry) && !string.Equals(entry.Result, Ok, StringComparison.OrdinalIgnoreCase);
    }

    public static IEnumerable<AuditEntry> Apply(IEnumerable<AuditEntry> entries, AuditFilter filter)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(filter);
        return entries.Where(e => Matches(e, filter));
    }

    public static bool Matches(AuditEntry entry, AuditFilter filter)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Since is { } since && entry.Time < since)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(filter.Tool) && !string.Equals(entry.Tool, filter.Tool, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(filter.Client) && !string.Equals(entry.Client, filter.Client, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var outcome = filter.Outcome switch
        {
            AuditOutcome.Ok => !IsDenied(entry) && !IsError(entry),
            AuditOutcome.Errors => IsError(entry),
            AuditOutcome.Denied => IsDenied(entry),
            _ => true,
        };
        if (!outcome)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(filter.Text))
        {
            return true;
        }

        var text = filter.Text.Trim();
        return entry.Tool.Contains(text, StringComparison.OrdinalIgnoreCase)
            || entry.Client.Contains(text, StringComparison.OrdinalIgnoreCase)
            || entry.Result.Contains(text, StringComparison.OrdinalIgnoreCase)
            || entry.Parameters.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Calls since local midnight and errors in the last 24 hours.</summary>
    public static AuditFigures Figures(IEnumerable<AuditEntry> entries, DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(zone);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var midnight = new DateTimeOffset(local.Date, local.Offset);
        var dayAgo = now.AddHours(-24);
        var calls = 0;
        var errors = 0;
        foreach (var e in entries)
        {
            if (e.Time >= midnight)
            {
                calls++;
            }

            if (e.Time >= dayAgo && IsError(e))
            {
                errors++;
            }
        }

        return new AuditFigures(calls, errors);
    }

    /// <summary>CSV with ';', every field quoted, local times. The audit log holds no mail content, so neither does this.</summary>
    public static string ToCsv(IEnumerable<AuditEntry> entries, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(zone);
        var sb = new StringBuilder();
        sb.Append("time;client;tool;result;approval;duration_ms;parameters").Append("\r\n");
        foreach (var e in entries)
        {
            var time = TimeZoneInfo.ConvertTime(e.Time, zone).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            sb.Append(Field(time)).Append(';')
                .Append(Field(e.Client)).Append(';')
                .Append(Field(e.Tool)).Append(';')
                .Append(Field(e.Result)).Append(';')
                .Append(Field(e.Approval.ToString())).Append(';')
                .Append(Field(e.DurationMs.ToString(CultureInfo.InvariantCulture))).Append(';')
                .Append(Field(e.Parameters)).Append("\r\n");
        }

        return sb.ToString();
    }

    private static string Field(string value)
    {
        // A leading =, +, - or @ would run as a formula in Excel.
        var safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
