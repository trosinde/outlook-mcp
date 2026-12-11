using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Fake;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Vacation;

namespace OutlookMcp.IntegrationTests;

/// <summary>
/// Page "Vacation decline" with the real service and view model on the fake adapter (change reset-rejected-declines):
/// a rejected invitation is listed under Rejected, and Offer again moves it back to the invitations.
/// </summary>
[Trait("Category", "Process")]
public sealed class VacationPageTests : IAsyncDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "outlookmcp-vacation-page", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly SqliteAuditLog _audit;
    private readonly SqliteVacationHandledStore _handled;
    private readonly VacationDeclineService _service;
    private readonly UiDispatcher _ui = new(Dispatcher.CurrentDispatcher);
    private readonly DateTimeOffset _reviewStart;

    public VacationPageTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"), TimeProvider.System);
        _settings.Load();
        _settings.Update(s => s.VacationDecline.Mode = VacationMode.ReportOnly);
        _audit = new SqliteAuditLog(Path.Combine(_dir, "audit.db"));
        _handled = new SqliteVacationHandledStore(Path.Combine(_dir, "audit.db"));

        var today = DateTime.Today;
        var monday = today.AddDays(((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7 is var d && d == 0 ? 7 : d);
        var start = new DateTimeOffset(monday, TimeZoneInfo.Local.GetUtcOffset(monday));
        _reviewStart = start.AddDays(2).AddHours(10);
        var world = new FakeWorld();
        var main = world.Add(new FakeAccount(new MailAccount("main", "Max Muster", "max.muster@example.com", AccountKind.Exchange, IsDefault: true)));
        main.Appointments.Add(new FakeAppointment
        {
            Subject = "Ferien", Start = start, End = start.AddDays(5), AllDay = true, Status = BusyStatus.OutOfOffice, Categories = ["Ferien"],
        });
        Invite(main, "review", "Review", _reviewStart);
        Invite(main, "kickoff", "Kick-off", start.AddDays(3).AddHours(9));

        var approvals = new ApprovalService(_ui, new ToastNotifier(NullLogger<ToastNotifier>.Instance), TimeProvider.System, NullLogger<ApprovalService>.Instance);
        _service = new VacationDeclineService(
            new FixedAdapterSource(new FakeOutlookAdapter(world)), _settings, _handled, _audit, approvals, TimeProvider.System, NullLogger<VacationDeclineService>.Instance);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Offer_again_moves_a_rejected_invitation_back_to_the_invitations()
    {
        await _handled.SetOutcomeAsync("review", _reviewStart, VacationOutcome.Rejected, DateTimeOffset.UtcNow, Ct);
        await _service.StartAsync(Ct);
        _service.TriggerNow();
        await WaitAsync(() => _service.LastResult?.Scan is not null);

        var page = new VacationDeclineViewModel(_settings, _service, _ui, NullLogger.Instance);
        var row = Assert.Single(page.Rejected);
        Assert.Equal("Review", row.Subject);
        Assert.True(page.HasRejected);
        Assert.DoesNotContain(page.Candidates, c => c.Subject == "Review");

        _settings.Update(s => s.ReadOnly = true); // Offer again sends nothing, so Read only does not block it
        await row.OfferAgainCommand.ExecuteAsync(null);

        Assert.Equal("Review will be offered again.", page.ResultText);
        Assert.Null(await _handled.GetAsync("review", _reviewStart, Ct));
        var after = new VacationDeclineViewModel(_settings, _service, _ui, NullLogger.Instance);
        Assert.Empty(after.Rejected);
        Assert.False(after.HasRejected);
        Assert.Contains(after.Candidates, c => c.Subject == "Review");

        var entry = Assert.Single(await _audit.ReadAsync(DateTimeOffset.UtcNow.AddHours(-1), 100, Ct), e => e.Result == VacationDeclineRunner.ResetResult);
        Assert.Equal(VacationDeclineRunner.AuditClient, entry.Client);
        Assert.Contains("\"mode\":\"offer_again\"", entry.Parameters, StringComparison.Ordinal);
        page.Dispose();
        after.Dispose();
    }

    [Fact]
    public async Task Decline_on_the_page_removes_the_invitation_from_the_list()
    {
        await _service.StartAsync(Ct);
        _service.TriggerNow();
        await WaitAsync(() => _service.LastResult?.Scan is not null);
        var page = new VacationDeclineViewModel(_settings, _service, _ui, NullLogger.Instance);
        var row = page.Candidates.Single(c => c.Subject == "Kick-off");

        await row.DeclineCommand.ExecuteAsync(null);

        Assert.Equal("Declined: Kick-off.", page.ResultText);
        Assert.DoesNotContain(page.Candidates, c => c.Subject == "Kick-off");
        var after = new VacationDeclineViewModel(_settings, _service, _ui, NullLogger.Instance);
        Assert.DoesNotContain(after.Candidates, c => c.Subject == "Kick-off");
        Assert.Contains(after.Candidates, c => c.Subject == "Review");
        page.Dispose();
        after.Dispose();
    }

    [Fact]
    public async Task After_a_run_in_mode_automatic_declined_invitations_are_not_listed()
    {
        _settings.Update(s => s.VacationDecline.Mode = VacationMode.Automatic);
        await _service.StartAsync(Ct);
        _service.TriggerNow();
        await WaitAsync(() => _service.LastResult?.Scan is not null);

        var page = new VacationDeclineViewModel(_settings, _service, _ui, NullLogger.Instance);

        Assert.Equal(2, _service.LastResult!.Declined);
        Assert.Empty(page.Candidates);
        page.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _service.StopAsync(CancellationToken.None);
        _service.Dispose();
        _handled.Dispose();
        _audit.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static void Invite(FakeAccount account, string id, string subject, DateTimeOffset start) =>
        account.Appointments.Add(new FakeAppointment
        {
            Id = id, Subject = subject, Start = start, End = start.AddHours(1), IsMeeting = true, UserIsOrganizer = false, Organizer = "Erika Beispiel",
            Attendees = [new Attendee("Erika Beispiel", "erika.beispiel@example.com", AttendeeType.Required, AttendeeResponse.Organizer)],
        });

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(50, Ct);
        }

        Assert.True(condition(), "The vacation helper did not finish its scan in 10 s.");
    }
}
