using OutlookMcp.Core;
using OutlookMcp.Core.Stores;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

public sealed class WriteToolTests : IAsyncDisposable
{
    private readonly ToolHarness _h = new();

    private FakeAccount Main => _h.World.Accounts[0];

    private string Inbox(int n) => Main.Mails.Where(m => m.Folder == FakeAccount.Inbox).OrderByDescending(m => m.Received).ElementAt(n).Id;

    private string Appointment(string subject) => Main.Appointments.Single(a => a.Subject == subject).Id;

    [Fact]
    public async Task Draft_is_saved_with_html_body_and_never_sent()
    {
        var json = await _h.OkAsync("outlook_mail_create_draft", new() { ["to"] = new[] { "a@example.com" }, ["subject"] = "Hallo", ["body"] = "**fett**" });

        var draft = Main.Mails.Single(m => m.Id == json.GetProperty("id").GetString());
        Assert.Equal("Drafts", draft.Folder);
        Assert.Contains("<strong>fett</strong>", draft.Body, StringComparison.Ordinal);
        Assert.Empty(_h.World.Outbox);
    }

    [Fact]
    public async Task Reply_draft_takes_recipient_subject_and_history_from_the_original()
    {
        var original = Main.Mails.Single(m => m.Id == Inbox(0));

        var json = await _h.OkAsync("outlook_mail_create_draft", new() { ["reply_to_id"] = original.Id, ["body"] = "Danke!" });

        var draft = Main.Mails.Single(m => m.Id == json.GetProperty("id").GetString());
        Assert.Equal("AW: " + original.Subject, draft.Subject);
        Assert.Equal(original.From?.Address, draft.To[0].Address);
        Assert.StartsWith("<p>Danke!</p>", draft.Body, StringComparison.Ordinal);
        Assert.Contains(original.Body, draft.Body, StringComparison.Ordinal);
        Assert.Empty(_h.World.Outbox);
    }

    [Fact]
    public async Task Categories_are_added_and_removed()
    {
        var id = Inbox(1); // has "Kunde"

        var json = await _h.OkAsync("outlook_mail_set_category", new() { ["id"] = id, ["add"] = new[] { "Intern" }, ["remove"] = new[] { "kunde" } });

        Assert.Equal(["Intern"], json.GetProperty("categories").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(["Intern"], Main.Mails.Single(m => m.Id == id).Categories);
    }

    [Fact]
    public async Task Category_change_needs_something_to_do()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_mail_set_category", new() { ["id"] = Inbox(0) }));
    }

    [Theory]
    [InlineData("tomorrow", FollowUpKind.Tomorrow)]
    [InlineData("next_week", FollowUpKind.NextWeek)]
    [InlineData("2026-11-20", FollowUpKind.Date)]
    public async Task Follow_up_is_set_and_cleared(string due, FollowUpKind kind)
    {
        var id = Inbox(0);

        await _h.OkAsync("outlook_mail_set_followup", new() { ["id"] = id, ["due"] = due });
        Assert.Equal(kind, Main.Mails.Single(m => m.Id == id).FollowUp?.Kind);

        await _h.OkAsync("outlook_mail_clear_followup", new() { ["id"] = id });
        Assert.Null(Main.Mails.Single(m => m.Id == id).FollowUp);
    }

    [Fact]
    public async Task Bad_follow_up_value_is_invalid()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_mail_set_followup", new() { ["id"] = Inbox(0), ["due"] = "soon" }));
    }

    [Fact]
    public async Task Send_only_from_own_exchange_accounts()
    {
        var code = await _h.ErrorCodeAsync("outlook_mail_send", new() { ["account"] = "Archiv", ["to"] = new[] { "a@example.com" }, ["subject"] = "x", ["body"] = "y" });

        Assert.Equal(ErrorCodes.InvalidArgument, code);
        Assert.Empty(_h.World.Outbox);
    }

    [Fact]
    public async Task Send_needs_recipients_and_subject()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_mail_send", new() { ["to"] = Array.Empty<string>(), ["subject"] = "x", ["body"] = "y" }));
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_mail_send", new() { ["to"] = new[] { "a@example.com" }, ["subject"] = " ", ["body"] = "y" }));
    }

    [Fact]
    public async Task Reply_is_sent_after_approval()
    {
        await _h.OkAsync("outlook_mail_reply", new() { ["id"] = Inbox(0), ["body"] = "Gerne." });

        Assert.Single(_h.World.Outbox, o => o.StartsWith("reply:", StringComparison.Ordinal));
        Assert.Equal("outlook_mail_reply", Assert.Single(_h.Approvals.Requests).Tool);
    }

    [Fact]
    public async Task Delete_moves_to_deleted_items()
    {
        var id = Inbox(0);

        await _h.OkAsync("outlook_mail_delete", new() { ["id"] = id });

        Assert.Equal("Deleted Items", Main.Mails.Single(m => m.Id == id).Folder);
    }

    [Fact]
    public async Task Own_appointment_is_created_without_asking()
    {
        var json = await _h.OkAsync("outlook_calendar_create", new()
        {
            ["subject"] = "Zahnarzt", ["start"] = "2026-11-20T10:00", ["end"] = "2026-11-20T11:00", ["body"] = "**Wichtig**", ["busy_status"] = "out_of_office",
        });

        var created = Main.Appointments.Single(a => a.Id == json.GetProperty("id").GetString());
        Assert.Equal("Wichtig", created.Body);
        Assert.Equal(BusyStatus.OutOfOffice, created.Status);
        Assert.False(created.IsMeeting);
        Assert.Empty(_h.Approvals.Requests);
    }

    [Fact]
    public async Task Draft_meeting_is_saved_without_invitations_and_meeting_sends_after_approval()
    {
        var args = new Dictionary<string, object?> { ["subject"] = "Abstimmung", ["start"] = "2026-11-20T10:00", ["end"] = "2026-11-20T11:00", ["attendees"] = new[] { "x@example.com" } };

        await _h.OkAsync("outlook_calendar_create_draft_meeting", args);
        Assert.Empty(_h.World.Outbox);

        await _h.OkAsync("outlook_calendar_create_meeting", args);
        Assert.Equal(["invitation:Abstimmung"], _h.World.Outbox);
        Assert.Equal(["x@example.com"], Assert.Single(_h.Approvals.Requests).To);
    }

    [Theory]
    [InlineData("2026-11-20T11:00", "2026-11-20T10:00")]
    [InlineData("morgen", "2026-11-20T10:00")]
    public async Task Bad_appointment_times_are_invalid(string start, string end)
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_create", new() { ["subject"] = "x", ["start"] = start, ["end"] = end }));
    }

    [Fact]
    public async Task Updating_an_own_appointment_does_not_ask()
    {
        await _h.OkAsync("outlook_calendar_update", new() { ["id"] = Appointment("Fokuszeit"), ["subject"] = "Fokus" });

        Assert.Empty(_h.Approvals.Requests);
        Assert.Single(Main.Appointments, a => a.Subject == "Fokus");
    }

    [Fact]
    public async Task Updating_a_meeting_with_attendees_asks_and_notifies()
    {
        var json = await _h.OkAsync("outlook_calendar_update", new() { ["id"] = Appointment("Teamrunde") + "#0", ["start"] = "2026-11-13T11:00" });

        Assert.Equal("outlook_calendar_update", Assert.Single(_h.Approvals.Requests).Tool);
        Assert.True(json.GetProperty("attendees_notified").GetBoolean());
        var series = Main.Appointments.Single(a => a.Subject == "Teamrunde");
        Assert.Equal(TimeSpan.FromHours(1), series.End - series.Start);
    }

    [Fact]
    public async Task Update_needs_a_change()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_update", new() { ["id"] = Appointment("Fokuszeit") }));
    }

    [Fact]
    public async Task Only_the_organizer_cancels_and_only_invitees_decline()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_cancel", new() { ["id"] = Appointment("Einladung Kunde") }));
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_decline", new() { ["id"] = Appointment("Teamrunde") + "#0" }));

        await _h.OkAsync("outlook_calendar_decline", new() { ["id"] = Appointment("Einladung Kunde"), ["message"] = "Leider nicht." });
        await _h.OkAsync("outlook_calendar_cancel", new() { ["id"] = Appointment("Teamrunde") + "#0" });

        Assert.Equal(["decline:Einladung Kunde", "cancel:Teamrunde"], _h.World.Outbox);
    }

    [Theory]
    [InlineData(AttendeeType.Resource)]
    [InlineData(AttendeeType.Optional)]
    public void Own_meeting_with_only_a_room_or_an_optional_attendee_affects_others(AttendeeType type)
    {
        var item = new CalendarItem(Summary(isMeeting: true), [new Attendee("Max Muster", "max.muster@example.com", type, AttendeeResponse.None)], "", BodyFormat.Text);

        Assert.True(item.OthersAffected);
    }

    [Fact]
    public void Own_appointment_without_attendees_affects_nobody()
    {
        Assert.False(new CalendarItem(Summary(isMeeting: false), [], "", BodyFormat.Text).OthersAffected);
        Assert.True(new CalendarItem(Summary(isMeeting: true), [], "", BodyFormat.Text, UserIsOrganizer: false).OthersAffected);
    }

    private static CalendarItemSummary Summary(bool isMeeting) =>
        new("x", "acc", "Fokus", ToolHarness.Now, ToolHarness.Now.AddHours(1), false, null, null, isMeeting, false, BusyStatus.Busy, []);

    [Fact]
    public async Task Delete_safe_refuses_meetings_with_others_and_deletes_own_appointments()
    {
        var code = await _h.ErrorCodeAsync("outlook_calendar_delete_safe", new() { ["id"] = Appointment("Teamrunde") + "#0" });
        var invitation = await _h.ErrorCodeAsync("outlook_calendar_delete_safe", new() { ["id"] = Appointment("Einladung Kunde") });
        await _h.OkAsync("outlook_calendar_delete_safe", new() { ["id"] = Appointment("Fokuszeit") });

        Assert.Equal(ErrorCodes.InvalidArgument, code);
        Assert.Equal(ErrorCodes.InvalidArgument, invitation);
        Assert.Contains(Main.Appointments, a => a.Subject == "Teamrunde");
        Assert.Contains(Main.Appointments, a => a.Subject == "Einladung Kunde");
        Assert.DoesNotContain(Main.Appointments, a => a.Subject == "Fokuszeit");
    }

    [Fact]
    public async Task Appointment_categories_are_changed()
    {
        var json = await _h.OkAsync("outlook_calendar_set_category", new() { ["id"] = Appointment("Fokuszeit"), ["add"] = new[] { "Privat" } });

        Assert.Equal(["Privat"], json.GetProperty("categories").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact]
    public async Task Delete_removes_an_appointment_after_approval()
    {
        await _h.OkAsync("outlook_calendar_delete", new() { ["id"] = Appointment("Fokuszeit") });

        Assert.DoesNotContain(Main.Appointments, a => a.Subject == "Fokuszeit");
        Assert.Single(_h.Approvals.Requests);
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();
}
