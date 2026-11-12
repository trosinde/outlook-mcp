using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Text;

namespace OutlookMcp.Core.Tools;

/// <summary>Reading calendar tools (spec section 4).</summary>
internal sealed class CalendarReadTools(ToolEnvironment env)
{
    private static readonly TimeSpan MaxListRange = TimeSpan.FromDays(366);

    [McpServerTool(Name = "outlook_calendar_list", Title = "List appointments", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists appointments overlapping a time range, earliest first. Each occurrence of a series is its own item. Default: the next 7 days.")]
    [RequiresCapability(AdapterCapabilities.ReadCalendar)]
    public Task<CallToolResult> ListAsync(
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        [Description("Range start, ISO 8601. Default: now.")] string? start = null,
        [Description("Range end, ISO 8601. Default: start + 7 days.")] string? end = null,
        [Description("Calendar folder path below the top folder. Default: the account's calendar.")] string? calendar = null,
        [Description("Maximum number of appointments, 1 to 500. Default 50.")] int limit = Limits.Default,
        [Description("Number of appointments to skip, for paging.")] int offset = 0,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var target = await env.ResolveAccountAsync(account, calendar: true, cancellationToken).ConfigureAwait(false);
        var from = DateInput.ParseOptional(start, env.Zone, nameof(start)) ?? env.Now;
        var to = DateInput.ParseOptional(end, env.Zone, nameof(end)) ?? from.AddDays(7);
        if (to <= from || to - from > MaxListRange)
        {
            throw OutlookException.Invalid("end must be after start and at most 366 days later.");
        }

        var page = await env.Adapter.Calendar.ListAsync(new CalendarQuery
        {
            AccountId = target.Id,
            Calendar = string.IsNullOrWhiteSpace(calendar) ? null : calendar.Trim(),
            Start = from,
            End = to,
            Limit = Limits.Normalize(limit),
            Offset = Limits.NormalizeOffset(offset),
        }, cancellationToken).ConfigureAwait(false);

        return new AppointmentListOut(target.DisplayName, [.. page.Items.Select(Map)], page.HasMore, TimeZones.Name(env.Zone));
    });

    [McpServerTool(Name = "outlook_calendar_get", Title = "Read an appointment", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads one appointment by id (from outlook_calendar_list) with attendees and body as Markdown.")]
    [RequiresCapability(AdapterCapabilities.ReadCalendar)]
    public Task<CallToolResult> GetAsync(
        [Description("Appointment id from outlook_calendar_list.")] string id,
        [Description("Maximum body length in characters. Default 20000.")] int max_body_chars = BodyText.DefaultMaxChars,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw OutlookException.Invalid("id is required.");
        }

        var item = await env.Adapter.Calendar.GetAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        await env.EnsureVisibleAsync(item.Summary.AccountId, calendar: true, cancellationToken).ConfigureAwait(false);
        var (body, truncated) = BodyText.Limit(BodyText.ToMarkdown(item.Body, item.BodyFormat), max_body_chars);
        return new AppointmentDetailOut(Map(item.Summary), item.Attendees, body, truncated, TimeZones.Name(env.Zone));
    });

    [McpServerTool(Name = "outlook_calendar_check_availability", Title = "Check availability", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Shows when people are busy in a time range (free/busy from Exchange) and whether each is free in the whole range.")]
    [RequiresCapability(AdapterCapabilities.FreeBusy)]
    public Task<CallToolResult> CheckAvailabilityAsync(
        [Description("E-mail addresses, 1 to 20.")] string[] attendees,
        [Description("Range start, ISO 8601.")] string start,
        [Description("Range end, ISO 8601, at most 31 days after start.")] string end,
        [Description("Resolution in minutes, 5 to 240. Default 30.")] int interval_minutes = 30,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var people = CleanAttendees(attendees, required: true);
        var (from, to) = Window(start, end);
        if (interval_minutes is < 5 or > 240)
        {
            throw OutlookException.Invalid("interval_minutes must be between 5 and 240.");
        }

        var result = await env.Adapter.Calendar.GetAvailabilityAsync(
            new AvailabilityQuery(people, from, to, TimeSpan.FromMinutes(interval_minutes)), cancellationToken).ConfigureAwait(false);

        return new AvailabilityListOut(env.Local(from), env.Local(to), [.. result.Select(a => new AvailabilityOut(
            a.Attendee,
            a.Resolved,
            a.Resolved && !a.Busy.Any(b => b.Status != BusyStatus.Free && b.Start < to && b.End > from),
            [.. a.Busy.Select(b => new SlotOut(env.Local(b.Start), env.Local(b.End), b.Status))]))], TimeZones.Name(env.Zone));
    });

    [McpServerTool(Name = "outlook_calendar_suggest_alternative", Title = "Suggest free slots", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Suggests free slots of a given length in which you and all given attendees are free, inside working hours (default Mon–Fri 08:00–18:00).")]
    [RequiresCapability(AdapterCapabilities.ReadCalendar)]
    public Task<CallToolResult> SuggestAlternativeAsync(
        [Description("Length of the meeting in minutes.")] int duration_minutes,
        [Description("Search from, ISO 8601. Default: now.")] string? start = null,
        [Description("Search until, ISO 8601, at most 31 days after start. Default: start + 7 days.")] string? end = null,
        [Description("E-mail addresses of other attendees (optional, needs free/busy).")] string[]? attendees = null,
        [Description("Maximum number of suggestions, 1 to 20. Default 5.")] int max_suggestions = 5,
        [Description("Start of the working day, HH:mm. Default 08:00.")] string workday_start = "08:00",
        [Description("End of the working day, HH:mm. Default 18:00.")] string workday_end = "18:00",
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        if (max_suggestions is < 1 or > 20)
        {
            throw OutlookException.Invalid("max_suggestions must be between 1 and 20.");
        }

        var from = DateInput.ParseOptional(start, env.Zone, nameof(start)) ?? env.Now;
        var to = DateInput.ParseOptional(end, env.Zone, nameof(end)) ?? from.AddDays(7);
        var people = CleanAttendees(attendees, required: false);
        var hours = new WorkingHours(ParseTime(workday_start, nameof(workday_start)), ParseTime(workday_end, nameof(workday_end)), WorkingHours.Default.Days);
        if (to <= from || to - from > SlotFinder.MaxWindow)
        {
            throw OutlookException.Invalid("end must be after start and at most 31 days later.");
        }

        // Own calendar from the default account, others from free/busy.
        var self = await env.ResolveAccountAsync(null, calendar: true, cancellationToken).ConfigureAwait(false);
        var own = await env.Adapter.Calendar.ListAsync(
            new CalendarQuery { AccountId = self.Id, Start = from, End = to, Limit = Limits.Maximum }, cancellationToken).ConfigureAwait(false);
        var busy = own.Items.Select(i => new BusySlot(i.Start, i.End, i.BusyStatus)).ToList();

        if (people.Count > 0)
        {
            if (!env.Adapter.Capabilities.HasFlag(AdapterCapabilities.FreeBusy))
            {
                throw new OutlookException(ErrorCodes.InvalidArgument, "This Outlook connection cannot read other people's free/busy; call without attendees.");
            }

            var others = await env.Adapter.Calendar.GetAvailabilityAsync(
                new AvailabilityQuery(people, from, to, SlotFinder.Step), cancellationToken).ConfigureAwait(false);
            var unresolved = others.Where(o => !o.Resolved).Select(o => o.Attendee).ToList();
            if (unresolved.Count > 0)
            {
                throw OutlookException.NotFound("Free/busy of " + string.Join(", ", unresolved));
            }

            busy.AddRange(others.SelectMany(o => o.Busy));
        }

        var slots = SlotFinder.Find(from, to, TimeSpan.FromMinutes(duration_minutes), busy, hours, env.Zone, max_suggestions);
        return new SuggestionListOut(duration_minutes, people, [.. slots.Select(s => new SuggestionOut(s.Start, s.End))], TimeZones.Name(env.Zone));
    });

    private AppointmentOut Map(CalendarItemSummary i) => new(
        i.Id, i.Subject, env.Local(i.Start), env.Local(i.End), i.AllDay, i.Location, i.Organizer, i.IsMeeting, i.IsRecurring, i.BusyStatus, i.Categories);

    private (DateTimeOffset From, DateTimeOffset To) Window(string start, string end)
    {
        var from = DateInput.Parse(start ?? throw OutlookException.Invalid("start is required."), env.Zone, nameof(start));
        var to = DateInput.Parse(end ?? throw OutlookException.Invalid("end is required."), env.Zone, nameof(end));
        if (to <= from || to - from > SlotFinder.MaxWindow)
        {
            throw OutlookException.Invalid("end must be after start and at most 31 days later.");
        }

        return (from, to);
    }

    private static List<string> CleanAttendees(string[]? attendees, bool required)
    {
        var list = (attendees ?? []).Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (required && list.Count == 0)
        {
            throw OutlookException.Invalid("attendees needs at least one address.");
        }

        return list.Count > 20 ? throw OutlookException.Invalid("attendees allows at most 20 addresses.") : list;
    }

    private static TimeOnly ParseTime(string value, string parameter) =>
        TimeOnly.TryParseExact(value?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw OutlookException.Invalid($"{parameter} must look like 08:00.");
}
