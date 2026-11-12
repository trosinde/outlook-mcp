namespace OutlookMcp.Core.Stores;

public sealed record WorkingHours(TimeOnly Start, TimeOnly End, IReadOnlySet<DayOfWeek> Days)
{
    public static WorkingHours Default { get; } = new(
        new TimeOnly(8, 0),
        new TimeOnly(18, 0),
        new HashSet<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday });
}

/// <summary>Free slots in which everybody is free (calendar-tools: free slots). Pure logic, no Outlook.</summary>
public static class SlotFinder
{
    public static readonly TimeSpan Step = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MaxWindow = TimeSpan.FromDays(31);

    public static IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> Find(
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        TimeSpan duration,
        IEnumerable<BusySlot> busy,
        WorkingHours hours,
        TimeZoneInfo zone,
        int maxSuggestions)
    {
        ArgumentNullException.ThrowIfNull(busy);
        ArgumentNullException.ThrowIfNull(hours);
        ArgumentNullException.ThrowIfNull(zone);
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromHours(24))
        {
            throw OutlookException.Invalid("duration_minutes must be between 1 and 1440.");
        }

        if (windowEnd <= windowStart || windowEnd - windowStart > MaxWindow)
        {
            throw OutlookException.Invalid("The search window must end after it starts and be at most 31 days long.");
        }

        if (hours.End <= hours.Start)
        {
            throw OutlookException.Invalid("workday_end must be after workday_start.");
        }

        var blocking = busy
            .Where(b => b.Status is BusyStatus.Busy or BusyStatus.Tentative or BusyStatus.OutOfOffice)
            .OrderBy(b => b.Start)
            .ToList();

        var result = new List<(DateTimeOffset, DateTimeOffset)>();
        var candidate = RoundUp(windowStart, zone);
        while (candidate + duration <= windowEnd && result.Count < maxSuggestions)
        {
            var end = candidate + duration;
            if (InWorkingHours(candidate, end, hours, zone) && !blocking.Any(b => b.Start < end && b.End > candidate))
            {
                result.Add((ToZone(candidate, zone), ToZone(end, zone)));
                candidate = end;
                continue;
            }

            candidate += Step;
        }

        return result;
    }

    private static bool InWorkingHours(DateTimeOffset start, DateTimeOffset end, WorkingHours hours, TimeZoneInfo zone)
    {
        var localStart = TimeZoneInfo.ConvertTime(start, zone);
        var localEnd = TimeZoneInfo.ConvertTime(end, zone);
        // Measured from the start day's midnight, so an end at 24:00 is not mistaken for 00:00.
        var endOfDay = localEnd.DateTime - localStart.Date;
        return hours.Days.Contains(localStart.DayOfWeek)
            && localStart.TimeOfDay >= hours.Start.ToTimeSpan()
            && endOfDay <= hours.End.ToTimeSpan();
    }

    private static DateTimeOffset RoundUp(DateTimeOffset value, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(value, zone);
        var remainder = local.Ticks % Step.Ticks;
        return remainder == 0 ? local : local.AddTicks(Step.Ticks - remainder);
    }

    private static DateTimeOffset ToZone(DateTimeOffset value, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(value, zone);
}
