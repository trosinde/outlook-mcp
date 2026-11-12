using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Text;
using static OutlookMcp.Core.Tools.WriteHelpers;

namespace OutlookMcp.Core.Tools;

/// <summary>Changing, sending and deleting calendar tools (spec section 4).</summary>
internal sealed class CalendarWriteTools(ToolEnvironment env)
{
    [McpServerTool(Name = "outlook_calendar_create", Title = "Create an appointment", Destructive = false, OpenWorld = false)]
    [Description("Creates an own appointment without attendees. For meetings use create_draft_meeting or create_meeting.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> CreateAsync(
        [Description("Subject.")] string subject,
        [Description("Start, ISO 8601.")] string start,
        [Description("End, ISO 8601.")] string end,
        [Description("All-day appointment. Default false.")] bool all_day = false,
        [Description("Location.")] string? location = null,
        [Description("Text as Markdown (stored as plain text).")] string? body = null,
        [Description("free, tentative, busy (default), out_of_office, working_elsewhere.")] string busy_status = "busy",
        [Description("Categories.")] string[]? categories = null,
        [Description("Reminder minutes before start; omit for Outlook's default.")] int? reminder_minutes = null,
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        [Description("Calendar folder path. Default: the account's calendar.")] string? calendar = null,
        CancellationToken cancellationToken = default) =>
        CreateCoreAsync(MeetingMode.Appointment, subject, start, end, all_day, location, body, busy_status, categories, reminder_minutes, account, calendar, null, null, cancellationToken);

    [McpServerTool(Name = "outlook_calendar_create_draft_meeting", Title = "Prepare a meeting", Destructive = false, OpenWorld = false)]
    [Description("Creates a meeting with attendees and saves it without sending invitations.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> CreateDraftMeetingAsync(
        [Description("Subject.")] string subject,
        [Description("Start, ISO 8601.")] string start,
        [Description("End, ISO 8601.")] string end,
        [Description("Required attendees (at least one).")] string[] attendees,
        [Description("Optional attendees.")] string[]? optional_attendees = null,
        [Description("Location.")] string? location = null,
        [Description("Text as Markdown (stored as plain text).")] string? body = null,
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        CancellationToken cancellationToken = default) =>
        CreateCoreAsync(MeetingMode.Draft, subject, start, end, false, location, body, "busy", null, null, account, null, attendees, optional_attendees, cancellationToken);

    [McpServerTool(Name = "outlook_calendar_create_meeting", Title = "Send a meeting invitation", Destructive = true, OpenWorld = true)]
    [Description("Creates a meeting and sends the invitations. Needs your approval by default.")]
    [RequiresCapability(AdapterCapabilities.SendCalendar)]
    public Task<CallToolResult> CreateMeetingAsync(
        [Description("Subject.")] string subject,
        [Description("Start, ISO 8601.")] string start,
        [Description("End, ISO 8601.")] string end,
        [Description("Required attendees (at least one).")] string[] attendees,
        [Description("Optional attendees.")] string[]? optional_attendees = null,
        [Description("Location.")] string? location = null,
        [Description("Text as Markdown (stored as plain text).")] string? body = null,
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        CancellationToken cancellationToken = default) =>
        CreateCoreAsync(MeetingMode.Send, subject, start, end, false, location, body, "busy", null, null, account, null, attendees, optional_attendees, cancellationToken);

    [McpServerTool(Name = "outlook_calendar_set_category", Title = "Set appointment categories", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Adds and/or removes categories on an appointment.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> SetCategoryAsync(
        [Description("Appointment id.")] string id,
        [Description("Categories to add.")] string[]? add = null,
        [Description("Categories to remove.")] string[]? remove = null,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
        var (plus, minus) = (Names(add), Names(remove));
        if (plus.Count + minus.Count == 0)
        {
            throw OutlookException.Invalid("Give at least one category in add or remove.");
        }

        var categories = await env.Adapter.CalendarWriter.SetCategoriesAsync(item.Summary.Id, plus, minus, cancellationToken).ConfigureAwait(false);
        return new { item.Summary.Id, Categories = categories };
    });

    [McpServerTool(Name = "outlook_calendar_update", Title = "Change an appointment", Destructive = true, OpenWorld = true)]
    [Description("Changes subject, time, location, text or busy status. For meetings you organize, the attendees get the update; " +
                 "then your approval is needed. Changing only start keeps the duration.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> UpdateAsync(
        [Description("Appointment id.")] string id,
        [Description("New subject.")] string? subject = null,
        [Description("New start, ISO 8601.")] string? start = null,
        [Description("New end, ISO 8601.")] string? end = null,
        [Description("New location.")] string? location = null,
        [Description("New text as Markdown (stored as plain text).")] string? body = null,
        [Description("free, tentative, busy, out_of_office, working_elsewhere.")] string? busy_status = null,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
        if (item.Summary.IsMeeting && !item.UserIsOrganizer)
        {
            throw OutlookException.Invalid("Only the organizer can change this meeting. Use outlook_calendar_decline or set_category instead.");
        }

        var change = new AppointmentChange
        {
            Subject = subject,
            Start = DateInput.ParseOptional(start, env.Zone, nameof(start)),
            End = DateInput.ParseOptional(end, env.Zone, nameof(end)),
            Location = location,
            Body = body is null ? null : MarkdownToHtml.ToPlainText(body),
            BusyStatus = busy_status is null ? null : ParseBusy(busy_status),
        };
        if (change.IsEmpty)
        {
            throw OutlookException.Invalid("Nothing to change: give at least one of subject, start, end, location, body, busy_status.");
        }

        var newStart = change.Start ?? item.Summary.Start;
        var newEnd = change.End ?? (change.Start is { } s ? s + (item.Summary.End - item.Summary.Start) : item.Summary.End);
        if (newEnd <= newStart)
        {
            throw OutlookException.Invalid("end must be after start.");
        }

        await env.Adapter.CalendarWriter.UpdateAsync(item.Summary.Id, change, cancellationToken).ConfigureAwait(false);
        return new { item.Summary.Id, Updated = true, AttendeesNotified = item.OthersAffected };
    });

    [McpServerTool(Name = "outlook_calendar_cancel", Title = "Cancel a meeting", Destructive = true, OpenWorld = true)]
    [Description("Cancels a meeting you organize: the attendees get the cancellation, the meeting is removed. Needs your approval by default.")]
    [RequiresCapability(AdapterCapabilities.SendCalendar)]
    public Task<CallToolResult> CancelAsync(
        [Description("Appointment id.")] string id,
        [Description("Message to the attendees, Markdown (plain text).")] string? message = null,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
        if (!item.Summary.IsMeeting || !item.UserIsOrganizer)
        {
            throw OutlookException.Invalid(item.Summary.IsMeeting
                ? "You are not the organizer; use outlook_calendar_decline."
                : "This is not a meeting; use outlook_calendar_delete.");
        }

        await env.Adapter.CalendarWriter.CancelAsync(item.Summary.Id, message is null ? null : MarkdownToHtml.ToPlainText(message), cancellationToken).ConfigureAwait(false);
        return new { item.Summary.Id, Cancelled = true };
    });

    [McpServerTool(Name = "outlook_calendar_decline", Title = "Decline a meeting", Destructive = true, OpenWorld = true)]
    [Description("Declines a meeting you were invited to and removes it from your calendar. Needs your approval by default.")]
    [RequiresCapability(AdapterCapabilities.SendCalendar)]
    public Task<CallToolResult> DeclineAsync(
        [Description("Appointment id.")] string id,
        [Description("Message to the organizer, Markdown (plain text).")] string? message = null,
        [Description("Send the response to the organizer. Default true.")] bool send_response = true,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
        if (!item.Summary.IsMeeting || item.UserIsOrganizer)
        {
            throw OutlookException.Invalid(item.Summary.IsMeeting
                ? "You organize this meeting; use outlook_calendar_cancel."
                : "This is not a meeting invitation; use outlook_calendar_delete.");
        }

        await env.Adapter.CalendarWriter.DeclineAsync(item.Summary.Id, message is null ? null : MarkdownToHtml.ToPlainText(message), send_response, cancellationToken).ConfigureAwait(false);
        return new { item.Summary.Id, Declined = true, ResponseSent = send_response };
    });

    [McpServerTool(Name = "outlook_calendar_delete", Title = "Delete an appointment", Destructive = true, OpenWorld = false)]
    [Description("Deletes an appointment without notifying anyone. For meetings prefer cancel (organizer) or decline (attendee). Needs your approval by default.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> DeleteAsync([Description("Appointment id.")] string id, CancellationToken cancellationToken = default) =>
        ToolResults.RunAsync(async () =>
        {
            var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
            await env.Adapter.CalendarWriter.DeleteAsync(item.Summary.Id, cancellationToken).ConfigureAwait(false);
            return new { item.Summary.Id, Deleted = true };
        });

    [McpServerTool(Name = "outlook_calendar_delete_safe", Title = "Delete own appointment safely", Destructive = true, OpenWorld = false)]
    [Description("Deletes only own appointments without other attendees. Meetings with attendees are refused, so nobody silently loses a meeting.")]
    [RequiresCapability(AdapterCapabilities.WriteCalendar)]
    public Task<CallToolResult> DeleteSafeAsync([Description("Appointment id.")] string id, CancellationToken cancellationToken = default) =>
        ToolResults.RunAsync(async () =>
        {
            var item = await VisibleAsync(id, cancellationToken).ConfigureAwait(false);
            if (item.OthersAffected)
            {
                throw OutlookException.Invalid(item.UserIsOrganizer
                    ? "This meeting has attendees; nothing was deleted. Use outlook_calendar_cancel to notify them."
                    : "This is a meeting of someone else; nothing was deleted. Use outlook_calendar_decline.");
            }

            await env.Adapter.CalendarWriter.DeleteAsync(item.Summary.Id, cancellationToken).ConfigureAwait(false);
            return new { item.Summary.Id, Deleted = true };
        });

    private Task<CallToolResult> CreateCoreAsync(
        MeetingMode mode, string subject, string start, string end, bool allDay, string? location, string? body, string busy,
        string[]? categories, int? reminder, string? account, string? calendar, string[]? required, string[]? optional, CancellationToken cancellationToken) =>
        ToolResults.RunAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(subject))
            {
                throw OutlookException.Invalid("subject is required.");
            }

            var from = DateInput.Parse(start ?? throw OutlookException.Invalid("start is required."), env.Zone, nameof(start));
            var to = DateInput.Parse(end ?? throw OutlookException.Invalid("end is required."), env.Zone, nameof(end));
            if (to <= from)
            {
                throw OutlookException.Invalid("end must be after start.");
            }

            if (reminder is < 0 or > 40_320)
            {
                throw OutlookException.Invalid("reminder_minutes must be between 0 and 40320.");
            }

            var target = await env.ResolveAccountAsync(account, calendar: true, cancellationToken).ConfigureAwait(false);
            var id = await env.Adapter.CalendarWriter.CreateAsync(new AppointmentDraft
            {
                AccountId = target.Id,
                Calendar = string.IsNullOrWhiteSpace(calendar) ? null : calendar.Trim(),
                Subject = subject.Trim(),
                Start = from,
                End = to,
                AllDay = allDay,
                Location = location,
                Body = MarkdownToHtml.ToPlainText(body),
                BusyStatus = ParseBusy(busy),
                Categories = Names(categories),
                ReminderMinutes = reminder,
                Required = mode == MeetingMode.Appointment ? [] : Addresses(required, "attendees", required: true),
                Optional = mode == MeetingMode.Appointment ? [] : Addresses(optional, "optional_attendees"),
                Mode = mode,
            }, cancellationToken).ConfigureAwait(false);
            return new { Id = id, Subject = subject.Trim(), Start = env.Local(from), End = env.Local(to), Sent = mode == MeetingMode.Send };
        });

    private async Task<CalendarItem> VisibleAsync(string id, CancellationToken cancellationToken)
    {
        var item = await env.Adapter.Calendar.GetAsync(RequireId(id), cancellationToken).ConfigureAwait(false);
        await env.EnsureVisibleAsync(item.Summary.AccountId, calendar: true, cancellationToken).ConfigureAwait(false);
        return item;
    }
}
