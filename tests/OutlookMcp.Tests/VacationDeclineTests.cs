using System.Text.Json;
using OutlookMcp.Core;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

/// <summary>Scan and run of the vacation helper against the fake adapter (vacation-decline spec).</summary>
public sealed class VacationDeclineTests : IDisposable
{
    private static readonly TimeSpan Plus1 = TimeSpan.FromHours(1);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vacation-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTime _time = new(); // 2026-11-12 08:00 UTC, a Thursday
    private readonly FakeWorld _world = new();
    private readonly FakeAccount _main;
    private readonly MemoryAudit _audit = new();
    private readonly ScriptedApprover _approver = new();
    private SqliteVacationHandledStore _store;

    public VacationDeclineTests()
    {
        _store = new SqliteVacationHandledStore(Path.Combine(_dir, "audit.db"));
        _main = _world.Add(new FakeAccount(new MailAccount("main", "Erika Beispiel", "erika@example.com", AccountKind.Exchange, IsDefault: true, Owner: new PersonName("Erika", "Beispiel"))));

        // Vacation Monday 30.11. to Friday 11.12.2026.
        _main.Appointments.Add(new FakeAppointment
        {
            Subject = "Winterferien", Start = Local(11, 30), End = Local(12, 12), AllDay = true, Status = BusyStatus.OutOfOffice, Categories = ["Ferien"],
        });
        Invitation("Review", Local(12, 2, 10), "Max Muster", body: "Agenda: Architektur");
        _main.Appointments.Add(new FakeAppointment
        {
            Id = "series", Subject = "Weekly Team", Start = Local(11, 23, 9), End = Local(11, 23, 10), IsMeeting = true, UserIsOrganizer = false,
            Organizer = "Muster, Max", WeeklyOccurrences = 4,
        });
        _main.Appointments.Add(new FakeAppointment
        {
            Subject = "Eigenes Meeting", Start = Local(12, 3, 14), End = Local(12, 3, 15), IsMeeting = true, Organizer = "Erika Beispiel",
            Attendees = [new Attendee("Kollege", "kollege@example.com", AttendeeType.Required, AttendeeResponse.Accepted)],
        });
        Invitation("Nachtschicht", Local(11, 29, 23), "Max Muster", end: Local(11, 30, 1));
        Invitation("Schon abgesagt", Local(12, 4, 9), "Max Muster", response: AttendeeResponse.Declined);
        Invitation("Nach den Ferien", Local(12, 14, 9), "Max Muster");

        var shared = _world.Add(new FakeAccount(new MailAccount("team", "Postfach Team", "team@example.com", AccountKind.Shared, IsDefault: false)));
        shared.Appointments.Add(new FakeAppointment { Subject = "Team-Einladung", Start = Local(12, 2, 11), End = Local(12, 2, 12), IsMeeting = true, UserIsOrganizer = false, Organizer = "Max Muster" });
    }

    private AppSettings Settings { get; } = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset Local(int month, int day, int hour = 0) => new(2026, month, day, hour, 0, 0, Plus1);

    [Fact]
    public async Task Scan_finds_the_period_and_only_invitations_of_others_that_start_in_it()
    {
        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        var period = Assert.Single(scan.Periods);
        Assert.Equal(new DateOnly(2026, 11, 30), period.FirstDay);
        Assert.Equal(new DateOnly(2026, 12, 11), period.LastDay);
        Assert.Equal(new DateOnly(2026, 12, 14), period.ReturnDate);
        Assert.Equal(["Weekly Team", "Review", "Weekly Team"], scan.Candidates.OrderBy(c => c.Start).Select(c => c.Subject));
        Assert.Equal(["series#1", "series#2"], scan.Candidates.Where(c => c.IsRecurring).Select(c => c.Id).Order());
        Assert.All(scan.Candidates, c => Assert.Equal("Erika Beispiel", c.MyName));
    }

    [Fact]
    public async Task Scan_reports_progress_until_every_meeting_is_checked()
    {
        var progress = new CollectProgress();

        await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct, progress);

        Assert.Equal(VacationScanPhase.Reading, progress.Items[0].Phase);
        Assert.Null(progress.Items[0].Total);
        var checking = progress.Items.Where(p => p.Phase == VacationScanPhase.Checking).ToList();
        Assert.NotEmpty(checking);
        Assert.All(checking, p => Assert.InRange(p.Done, 0, p.Total!.Value));
        Assert.Equal(checking[^1].Total, checking[^1].Done);
        Assert.True(progress.Items.Where(p => p.Phase == VacationScanPhase.Reading).Max(p => p.Done) >= checking[^1].Total);
    }

    [Fact]
    public async Task Run_reports_one_step_per_candidate()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        var progress = new CollectProgress();

        var result = await Runner().RunAsync(Settings, Ct, progress);

        var declining = progress.Items.Where(p => p.Phase == VacationScanPhase.Declining).ToList();
        Assert.Equal(result.Found, declining[^1].Total);
        Assert.Equal(declining[^1].Total, declining[^1].Done);
        Assert.Equal(VacationScanPhase.Reading, progress.Items[0].Phase);
    }

    [Fact]
    public async Task Check_now_in_mode_off_scans_but_acts_on_nothing()
    {
        Settings.VacationDecline.Mode = VacationMode.Off;

        var result = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);

        Assert.Equal(VacationRunStatus.Off, result.Status);
        Assert.Equal(3, result.Scan!.Candidates.Count);
        Assert.Equal(0, result.Declined + result.Reported);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task Candidates_carry_the_names_from_the_directory()
    {
        _main.Appointments.Add(new FakeAppointment
        {
            Subject = "Planung", Start = Local(12, 7, 10), End = Local(12, 7, 11), IsMeeting = true, UserIsOrganizer = false,
            Organizer = "Muster Max Abteilung", OrganizerName = new PersonName("Max", "Muster"),
        });

        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        var planung = scan.Candidates.Single(c => c.Subject == "Planung");
        Assert.Equal(new PersonName("Max", "Muster"), planung.OrganizerName);
        Assert.Equal(new PersonName("Erika", "Beispiel"), planung.Me);
        Assert.StartsWith("Hallo Max,", Runner().Render(Settings.VacationDecline, planung).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Meetings_the_organizer_cancelled_are_not_listed()
    {
        _main.Appointments.Add(new FakeAppointment
        {
            Subject = "Abgesagt: Shopfloor", Start = Local(12, 8, 10), End = Local(12, 8, 11), IsMeeting = true, UserIsOrganizer = false,
            Organizer = "Max Muster", IsCanceled = true,
        });

        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        Assert.DoesNotContain(scan.Candidates, c => c.Subject == "Abgesagt: Shopfloor");
    }

    [Fact]
    public async Task Manual_decline_from_the_page_declines_one_invitation_in_any_mode()
    {
        // Mode Off: "Check now" only lists; the user then declines one invitation himself.
        var listed = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        var review = listed.Scan!.Candidates.Single(c => c.Subject == "Review");

        var result = await Runner().DeclineOneAsync(Settings, review, "Bin in den Ferien. Gruss Erika", Ct);

        Assert.Equal(1, result.Declined);
        Assert.Contains("decline:Review", _world.Outbox);
        Assert.Single(_world.DeclineResponses, r => r.Message == "Bin in den Ferien. Gruss Erika");
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(ApprovalSource.User, entry.Approval);
        using var json = JsonDocument.Parse(entry.Parameters);
        Assert.Equal("manual", json.RootElement.GetProperty("mode").GetString());
        Assert.True(json.RootElement.GetProperty("text_edited").GetBoolean());
        Assert.DoesNotContain("Gruss", entry.Parameters, StringComparison.Ordinal);

        var again = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        Assert.DoesNotContain(again.Scan!.Candidates, c => c.Subject == "Review");
    }

    [Fact]
    public async Task Manual_decline_without_own_text_uses_the_template()
    {
        var listed = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        var review = listed.Scan!.Candidates.Single(c => c.Subject == "Review");

        await Runner().DeclineOneAsync(Settings, review, null, Ct);

        Assert.Single(_world.DeclineResponses, r => r.Message!.StartsWith("Hallo Max,", StringComparison.Ordinal));
        using var json = JsonDocument.Parse(Assert.Single(_audit.Entries).Parameters);
        Assert.False(json.RootElement.GetProperty("text_edited").GetBoolean());
    }

    [Fact]
    public async Task Manual_decline_is_refused_in_read_only()
    {
        var listed = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        Settings.ReadOnly = true;

        var result = await Runner().DeclineOneAsync(Settings, listed.Scan!.Candidates[0], null, Ct);

        Assert.Equal(0, result.Declined);
        Assert.Equal(ErrorCodes.DeniedByPolicy, result.ErrorCode);
        Assert.Empty(_world.Outbox);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task Automatic_declines_each_occurrence_alone_with_the_rendered_text()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationRunStatus.Done, result.Status);
        Assert.Equal(3, result.Declined);
        var review = Assert.Single(_world.DeclineResponses, r => _world.Outbox.Contains("decline:Review") && r.Message!.Contains("«Review»", StringComparison.Ordinal));
        Assert.StartsWith("Hallo Max,", review.Message, StringComparison.Ordinal);
        Assert.Contains("am 02.12.2026 10:00", review.Message, StringComparison.Ordinal);
        Assert.Contains("vom 30.11.2026 bis 11.12.2026", review.Message, StringComparison.Ordinal);
        Assert.Contains("Ab 14.12.2026 bin ich wieder da.", review.Message, StringComparison.Ordinal);
        Assert.EndsWith("Erika Beispiel", review.Message, StringComparison.Ordinal);

        var series = _main.Appointments.Single(a => a.Id == "series");
        Assert.Equal([1, 2], series.RemovedOccurrences.Order());
        Assert.Contains(_main.Appointments, a => a.Subject == "Eigenes Meeting");
        Assert.Contains(_main.Appointments, a => a.Subject == "Nachtschicht");
    }

    [Fact]
    public async Task A_run_lists_only_what_is_still_open_afterwards()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(3, result.Declined);
        Assert.Equal(3, result.Found);
        Assert.Empty(result.Scan!.Candidates); // declined in this run: not listed for "Decline" again
    }

    [Fact]
    public async Task A_run_in_mode_ask_lists_rejected_ones_under_rejected_and_keeps_unanswered_ones()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = p => new VacationAnswer(p.Candidate.Subject == "Review" ? ApprovalAnswer.Denied : ApprovalAnswer.TimedOut);

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal("Review", Assert.Single(result.Scan!.Rejected).Subject);
        Assert.Equal(["Weekly Team", "Weekly Team"], result.Scan.Candidates.Select(c => c.Subject));
        Assert.All(result.Scan.Candidates, c => Assert.NotNull(c.State?.LastAsked));
    }

    [Fact]
    public async Task Manual_decline_of_an_invitation_declined_meanwhile_sends_nothing_again()
    {
        var listed = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        var review = listed.Scan!.Candidates.Single(c => c.Subject == "Review");
        await Runner().DeclineOneAsync(Settings, review, null, Ct);

        var again = await Runner().DeclineOneAsync(Settings, review, null, Ct); // stale page: same row clicked again

        Assert.Equal(1, again.Declined);
        Assert.Single(_world.Outbox, o => o == "decline:Review");
        Assert.Single(_audit.Entries);
    }

    [Fact]
    public async Task Automatic_decline_is_audited_without_the_text()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;

        await Runner().RunAsync(Settings, Ct);

        var entry = _audit.Entries.Single(e => e.Parameters.Contains("\"Review\"", StringComparison.Ordinal));
        Assert.Equal("Vacation decline", entry.Client);
        Assert.Equal("outlook_calendar_decline", entry.Tool);
        Assert.Equal("ok", entry.Result);
        Assert.Equal(ApprovalSource.Policy, entry.Approval);
        using var json = JsonDocument.Parse(entry.Parameters);
        Assert.Equal("Max Muster", json.RootElement.GetProperty("organizer").GetString());
        Assert.Equal("2026-12-02T10:00:00+01:00", json.RootElement.GetProperty("start").GetString());
        Assert.Equal("automatic", json.RootElement.GetProperty("mode").GetString());
        Assert.False(json.RootElement.GetProperty("text_edited").GetBoolean());
        Assert.Equal("default", json.RootElement.GetProperty("template").GetString());
        Assert.DoesNotContain("Hallo", entry.Parameters, StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_a_restart_nothing_is_declined_or_reported_twice()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        await Runner().RunAsync(Settings, Ct);
        _world.Outbox.Clear();
        _audit.Entries.Clear();
        _store.Dispose();
        _store = new SqliteVacationHandledStore(Path.Combine(_dir, "audit.db"));
        Invitation("Review", Local(12, 2, 10), "Max Muster", id: _world.Accounts[0].Appointments.Count + "-again"); // Outlook keeps showing it

        var again = await Runner().RunAsync(Settings, Ct);
        Settings.VacationDecline.Mode = VacationMode.ReportOnly;
        var reported = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(1, again.Declined); // only the new item, not the handled ones
        Assert.Equal(0, reported.Reported);
    }

    [Fact]
    public async Task Report_only_lists_and_logs_once_but_declines_nothing()
    {
        Settings.VacationDecline.Mode = VacationMode.ReportOnly;

        var first = await Runner().RunAsync(Settings, Ct);
        var second = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(3, first.Reported);
        Assert.Equal(0, second.Reported);
        Assert.Equal(3, second.Scan!.Candidates.Count); // still listed on the page
        Assert.Empty(_world.Outbox);
        Assert.All(_audit.Entries, e => Assert.Equal("reported", e.Result));
        Assert.Equal(3, _audit.Entries.Count);
    }

    [Fact]
    public async Task Read_only_wins_over_automatic()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        Settings.ReadOnly = true;

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationMode.ReportOnly, result.Mode);
        Assert.Equal(3, result.Reported);
        Assert.Empty(_world.Outbox);
    }

    [Fact]
    public async Task Off_scans_nothing()
    {
        _world.FailWith = ErrorCodes.OutlookNotRunning;

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationRunStatus.Off, result.Status);
        Assert.Null(result.Scan);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task Edited_text_is_sent_and_marked_in_the_audit()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = p => p.Candidate.Subject == "Review"
            ? new VacationAnswer(ApprovalAnswer.Approved, "Hallo Max, bin weg.")
            : new VacationAnswer(ApprovalAnswer.Approved);

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(3, result.Declined);
        Assert.Equal(3, _approver.Prompts.Count);
        Assert.Contains(_approver.Prompts, p => p.Text.StartsWith("Hallo Max,", StringComparison.Ordinal) && p.ExpiresAt == _time.GetUtcNow().AddSeconds(120));
        Assert.Contains(_world.DeclineResponses, r => r.Message == "Hallo Max, bin weg.");
        var entry = _audit.Entries.Single(e => e.Parameters.Contains("\"Review\"", StringComparison.Ordinal));
        Assert.Equal(ApprovalSource.User, entry.Approval);
        using var json = JsonDocument.Parse(entry.Parameters);
        Assert.Equal("approved", json.RootElement.GetProperty("mode").GetString());
        Assert.True(json.RootElement.GetProperty("text_edited").GetBoolean());
        Assert.Equal(2, _audit.Entries.Count(e => e.Parameters.Contains("\"text_edited\":false", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Reject_sends_nothing_and_is_not_offered_again()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = _ => new VacationAnswer(ApprovalAnswer.Denied);

        var first = await Runner().RunAsync(Settings, Ct);
        _time.Advance(TimeSpan.FromDays(1));
        var second = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(3, first.Rejected);
        Assert.Empty(second.Scan!.Candidates);
        Assert.Empty(_world.Outbox);
        Assert.Equal(3, _approver.Prompts.Count);
        Assert.All(_audit.Entries, e => Assert.Equal(ErrorCodes.DeniedByUser, e.Result));
        Assert.All(_audit.Entries, e => Assert.Equal(ApprovalSource.DeniedByUser, e.Approval));
    }

    [Fact]
    public async Task Rejected_occurrences_are_listed_apart_and_declined_failed_or_cancelled_ones_are_not()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        Invitation("Wird abgesagt", Local(12, 7, 9), "Max Muster", id: "cancel-later");
        Invitation("Scheitert", Local(12, 8, 9), "Max Muster", id: "fails");
        await _store.SetOutcomeAsync("fails", Local(12, 8, 9), VacationOutcome.Failed, _time.GetUtcNow(), Ct);
        _approver.Answer = p => new VacationAnswer(p.Candidate.Subject is "Review" or "Wird abgesagt" ? ApprovalAnswer.Denied : ApprovalAnswer.Approved);

        await Runner().RunAsync(Settings, Ct);
        _main.Appointments.RemoveAll(a => a.Id == "cancel-later");
        _main.Appointments.Add(new FakeAppointment
        {
            Id = "cancel-later", Subject = "Wird abgesagt", Start = Local(12, 7, 9), End = Local(12, 7, 10), IsMeeting = true, UserIsOrganizer = false,
            Organizer = "Max Muster", IsCanceled = true,
        });
        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        var rejected = Assert.Single(scan.Rejected);
        Assert.Equal("Review", rejected.Subject);
        Assert.Equal(VacationOutcome.Rejected, rejected.State!.Outcome);
        Assert.Empty(scan.Candidates); // the series occurrences were declined
    }

    [Fact]
    public async Task Offer_again_forgets_the_rejection_and_asks_again_the_same_day()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = _ => new VacationAnswer(ApprovalAnswer.Denied);
        await Runner().RunAsync(Settings, Ct);
        var review = (await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct)).Rejected.Single(c => c.Subject == "Review");
        _audit.Entries.Clear();

        Assert.True(await Runner().OfferAgainAsync(review, Ct));

        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(VacationDeclineRunner.AuditClient, entry.Client);
        Assert.Equal("reset", entry.Result);
        Assert.Equal(ApprovalSource.User, entry.Approval);
        using (var json = JsonDocument.Parse(entry.Parameters))
        {
            Assert.Equal("offer_again", json.RootElement.GetProperty("mode").GetString());
            Assert.Equal("Review", json.RootElement.GetProperty("subject").GetString());
            Assert.False(json.RootElement.TryGetProperty("text_edited", out _));
            Assert.False(json.RootElement.TryGetProperty("template", out _));
        }

        _approver.Prompts.Clear();
        _approver.Answer = _ => new VacationAnswer(ApprovalAnswer.Approved);
        _time.Advance(TimeSpan.FromMinutes(15));
        var next = await Runner().RunAsync(Settings, Ct);

        Assert.Equal("Review", Assert.Single(_approver.Prompts).Candidate.Subject);
        Assert.Equal(1, next.Declined);
        Assert.DoesNotContain(next.Scan!.Rejected, c => c.Subject == "Review");
    }

    [Fact]
    public async Task Offer_again_in_automatic_declines_at_the_next_scan_and_works_in_read_only()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = _ => new VacationAnswer(ApprovalAnswer.Denied);
        await Runner().RunAsync(Settings, Ct);
        var review = (await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct)).Rejected.Single(c => c.Subject == "Review");
        Settings.ReadOnly = true;

        Assert.True(await Runner().OfferAgainAsync(review, Ct));
        Assert.Contains((await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct)).Candidates, c => c.Subject == "Review");
        Assert.Empty(_world.Outbox);

        Settings.ReadOnly = false;
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        var next = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(1, next.Declined);
        Assert.Contains("decline:Review", _world.Outbox);
    }

    [Fact]
    public async Task Offer_again_never_undoes_a_decline()
    {
        var listed = await Runner().RunAsync(Settings, Ct, scanWhenOff: true);
        var review = listed.Scan!.Candidates.Single(c => c.Subject == "Review");
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        await Runner().RunAsync(Settings, Ct);
        _audit.Entries.Clear();

        Assert.False(await Runner().OfferAgainAsync(review, Ct));

        Assert.Equal(VacationOutcome.Declined, (await _store.GetAsync(review.Id, review.Start, Ct))!.Outcome);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task Handled_store_resets_only_rejected_occurrences()
    {
        var start = Local(12, 2, 10);
        var now = _time.GetUtcNow();
        await _store.SetAskedAsync("r", start, now, Ct);
        await _store.SetOutcomeAsync("r", start, VacationOutcome.Rejected, now, Ct);
        await _store.SetOutcomeAsync("d", start, VacationOutcome.Declined, now, Ct);
        await _store.SetOutcomeAsync("f", start, VacationOutcome.Failed, now, Ct);

        Assert.True(await _store.ResetRejectedAsync("r", start, Ct));
        Assert.False(await _store.ResetRejectedAsync("d", start, Ct));
        Assert.False(await _store.ResetRejectedAsync("f", start, Ct));
        Assert.False(await _store.ResetRejectedAsync("unknown", start, Ct));

        Assert.Null(await _store.GetAsync("r", start, Ct));
        Assert.Equal(VacationOutcome.Declined, (await _store.GetAsync("d", start, Ct))!.Outcome);
        Assert.Equal(VacationOutcome.Failed, (await _store.GetAsync("f", start, Ct))!.Outcome);
    }

    [Fact]
    public async Task Timeout_asks_again_only_the_next_day()
    {
        Settings.VacationDecline.Mode = VacationMode.Ask;
        _approver.Answer = _ => new VacationAnswer(ApprovalAnswer.TimedOut);

        await Runner().RunAsync(Settings, Ct);
        _time.Advance(TimeSpan.FromMinutes(15));
        await Runner().RunAsync(Settings, Ct);
        Assert.Equal(3, _approver.Prompts.Count);

        _time.Advance(TimeSpan.FromDays(1));
        await Runner().RunAsync(Settings, Ct);
        Assert.Equal(6, _approver.Prompts.Count);
        Assert.Empty(_world.Outbox);
        Assert.Contains(_audit.Entries, e => e.Approval == ApprovalSource.TimedOut);
    }

    [Fact]
    public async Task Closed_outlook_skips_the_scan_without_error()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        _world.FailWith = ErrorCodes.OutlookNotRunning;

        var closed = await Runner().RunAsync(Settings, Ct);
        _world.FailWith = null;
        var back = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationRunStatus.Skipped, closed.Status);
        Assert.Equal(AdapterState.NotRunning, closed.Health);
        Assert.Equal(3, back.Declined);
        Assert.DoesNotContain(_audit.Entries, e => e.Result == ErrorCodes.OutlookNotRunning);
    }

    [Fact]
    public async Task Open_security_prompt_skips_the_scan()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        _world.State = AdapterState.SecurityPrompt;

        var result = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationRunStatus.Skipped, result.Status);
        Assert.Empty(_world.Outbox);
    }

    [Fact]
    public async Task Security_prompt_while_sending_stops_the_run_and_retries_later()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        _world.FailDeclineWith = ErrorCodes.SecurityPrompt;

        var blocked = await Runner().RunAsync(Settings, Ct);
        _world.FailDeclineWith = null;
        var retried = await Runner().RunAsync(Settings, Ct);

        Assert.Equal(VacationRunStatus.Aborted, blocked.Status);
        Assert.Equal(ErrorCodes.SecurityPrompt, blocked.ErrorCode);
        Assert.Single(_audit.Entries, e => e.Result == ErrorCodes.SecurityPrompt);
        Assert.Equal(3, retried.Declined);
    }

    [Fact]
    public async Task Three_failures_mark_the_occurrence_as_handled()
    {
        Settings.VacationDecline.Mode = VacationMode.Automatic;
        _world.FailDeclineWith = ErrorCodes.NotFound;

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(3, (await Runner().RunAsync(Settings, Ct)).Failed);
        }

        _world.FailDeclineWith = null;
        var after = await Runner().RunAsync(Settings, Ct);

        Assert.Empty(after.Scan!.Candidates);
        Assert.Equal(0, after.Declined);
    }

    [Fact]
    public async Task Tag_in_the_body_of_an_own_appointment_marks_vacation()
    {
        _main.Appointments.RemoveAll(a => a.Subject == "Winterferien");
        _main.Appointments.Add(new FakeAppointment { Subject = "Weg", Start = Local(12, 1), End = Local(12, 3), AllDay = true, Body = "Bin weg [OOO]" });
        Settings.VacationDecline.Rules = [new VacationRule { Kind = VacationRuleKind.Tag, Value = "[ooo]" }];

        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        var period = Assert.Single(scan.Periods);
        Assert.Equal(["Tag [ooo]"], period.Rules);
        Assert.Equal(["Review"], scan.Candidates.Select(c => c.Subject));
    }

    [Fact]
    public async Task Vacation_beyond_the_look_ahead_is_not_scanned()
    {
        Settings.VacationDecline.LookAheadDays = 7;

        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        Assert.Empty(scan.Candidates);
    }

    [Fact]
    public async Task Meeting_organised_by_the_user_with_attendees_is_never_vacation()
    {
        _main.Appointments.RemoveAll(a => a.Subject == "Winterferien");
        _main.Appointments.Add(new FakeAppointment
        {
            Subject = "Ferien-Übergabe", Start = Local(12, 1), End = Local(12, 3), AllDay = true, IsMeeting = true, Categories = ["Ferien"],
            Attendees = [new Attendee("Kollege", "kollege@example.com", AttendeeType.Required, AttendeeResponse.Accepted)],
        });

        var scan = await Scanner().ScanAsync(Settings.VacationDecline, _store, Ct);

        Assert.Empty(scan.Periods);
    }

    [Fact]
    public async Task Handled_store_keeps_state_counts_declines_and_forgets_old_entries()
    {
        var start = Local(12, 2, 10);
        var now = _time.GetUtcNow();

        Assert.Null(await _store.GetAsync("x", start, Ct));
        Assert.Equal(1, await _store.AddFailureAsync("x", start, now, Ct));
        Assert.Equal(2, await _store.AddFailureAsync("x", start, now, Ct));
        await _store.SetAskedAsync("x", start, now, Ct);
        await _store.SetReportedAsync("x", start, now, Ct);
        await _store.SetOutcomeAsync("x", start, VacationOutcome.Declined, now, Ct);
        await _store.SetOutcomeAsync("y", start.AddDays(30), VacationOutcome.Declined, now.AddDays(-2), Ct);

        var state = await _store.GetAsync("x", start, Ct);
        Assert.Equal(new HandledState(VacationOutcome.Declined, 2, now, true), state);
        Assert.Null(await _store.GetAsync("x", start.AddDays(7), Ct)); // another occurrence of the same series
        Assert.Equal(1, await _store.CountDeclinedSinceAsync(now.AddHours(-1), Ct));
        Assert.Equal(1, await _store.DeleteStartedBeforeAsync(start.AddDays(1), Ct));
        Assert.Null(await _store.GetAsync("x", start, Ct));
    }

    [Fact]
    public void Preview_renders_a_custom_template_and_reports_unknown_placeholders()
    {
        Settings.VacationDecline.Template = "Hi {organizer_first_name}, {foo} bis {vacation_end}";
        var period = new VacationPeriod(new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 11), Local(11, 30), Local(12, 12), ["Category Ferien"]);
        var candidate = new VacationCandidate("id", "main", "Review", "Muster, Max", Local(12, 2, 10), Local(12, 2, 11), false, period, null, "Erika", null);

        var text = Runner().Render(Settings.VacationDecline, candidate);

        Assert.Equal("Hi Max, {foo} bis 11.12.2026", text.Text);
        Assert.Equal(["foo"], text.Unknown);
        Assert.False(Settings.VacationDecline.UsesDefaultTemplate);
    }

    public void Dispose()
    {
        _store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private void Invitation(
        string subject, DateTimeOffset start, string organizer, DateTimeOffset? end = null, AttendeeResponse response = AttendeeResponse.Accepted, string body = "", string? id = null) =>
        _main.Appointments.Add(new FakeAppointment
        {
            Id = id ?? "a-" + Guid.NewGuid().ToString("N"),
            Subject = subject, Start = start, End = end ?? start.AddHours(1), IsMeeting = true, UserIsOrganizer = false, Organizer = organizer,
            MyResponse = response, Body = body,
            Attendees = [new Attendee(organizer, "max.muster@example.com", AttendeeType.Required, AttendeeResponse.Organizer)],
        });

    private VacationScanner Scanner() =>
        new(new FakeOutlookAdapter(_world), new SettingsAccountVisibility(() => Settings), ToolHarness.Zone, _time);

    private VacationDeclineRunner Runner()
    {
        var adapter = new FakeOutlookAdapter(_world);
        return new VacationDeclineRunner(adapter, new VacationScanner(adapter, new SettingsAccountVisibility(() => Settings), ToolHarness.Zone, _time),
            _store, _audit, _approver, ToolHarness.Zone, _time);
    }

    private sealed class CollectProgress : IProgress<VacationProgress>
    {
        public List<VacationProgress> Items { get; } = [];

        public void Report(VacationProgress value) => Items.Add(value);
    }

    private sealed class ScriptedApprover : IVacationApprover
    {
        public Func<VacationPrompt, VacationAnswer> Answer { get; set; } = _ => new VacationAnswer(ApprovalAnswer.Approved);

        public List<VacationPrompt> Prompts { get; } = [];

        public Task<VacationAnswer> AskAsync(VacationPrompt prompt, CancellationToken cancellationToken)
        {
            Prompts.Add(prompt);
            return Task.FromResult(Answer(prompt));
        }
    }
}
