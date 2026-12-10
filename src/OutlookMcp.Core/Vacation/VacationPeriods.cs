namespace OutlookMcp.Core.Vacation;

/// <summary>One own appointment that a rule marked as vacation.</summary>
/// <param name="Rule">Label of the matching rule, e.g. "Category Ferien".</param>
public sealed record VacationEntry(DateTimeOffset Start, DateTimeOffset End, bool AllDay, string Rule);

/// <summary>Merged vacation (design D2): dates in local time for the text, exact times for the candidate check.</summary>
public sealed record VacationPeriod(DateOnly FirstDay, DateOnly LastDay, DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<string> Rules)
{
    /// <summary>First weekday (Monday to Friday) after the period.</summary>
    public DateOnly ReturnDate
    {
        get
        {
            var day = LastDay.AddDays(1);
            while (IsWeekend(day))
            {
                day = day.AddDays(1);
            }

            return day;
        }
    }

    /// <summary>Only a start inside counts: an occurrence that started before the vacation is not declined (design D3).</summary>
    public bool Contains(DateTimeOffset start) => start >= Start && start < End;

    internal static bool IsWeekend(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}

public static class VacationPeriods
{
    /// <summary>Overlapping, touching and weekend-separated entries form one period (vacation-decline spec).</summary>
    public static IReadOnlyList<VacationPeriod> Build(IEnumerable<VacationEntry> entries, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(zone);
        var ordered = entries.Where(e => e.End > e.Start)
            .Select(e => (Entry: e, First: Day(e.Start, zone), Last: Day(e.End.AddTicks(-1), zone)))
            .OrderBy(e => e.First)
            .ThenBy(e => e.Entry.Start)
            .ToList();

        var periods = new List<VacationPeriod>();
        foreach (var (entry, first, last) in ordered)
        {
            if (periods.Count > 0 && Joins(periods[^1].LastDay, first))
            {
                var p = periods[^1];
                periods[^1] = p with
                {
                    LastDay = last > p.LastDay ? last : p.LastDay,
                    Start = entry.Start < p.Start ? entry.Start : p.Start,
                    End = entry.End > p.End ? entry.End : p.End,
                    Rules = p.Rules.Contains(entry.Rule, StringComparer.OrdinalIgnoreCase) ? p.Rules : [.. p.Rules, entry.Rule],
                };
            }
            else
            {
                periods.Add(new VacationPeriod(first, last, entry.Start, entry.End, [entry.Rule]));
            }
        }

        return periods;
    }

    /// <summary>True when every day between the two is a weekend day (or there is none).</summary>
    private static bool Joins(DateOnly lastDay, DateOnly nextFirst)
    {
        for (var day = lastDay.AddDays(1); day < nextFirst; day = day.AddDays(1))
        {
            if (!VacationPeriod.IsWeekend(day))
            {
                return false;
            }
        }

        return true;
    }

    private static DateOnly Day(DateTimeOffset value, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, zone).DateTime);
}
