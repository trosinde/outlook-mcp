using Microsoft.Extensions.Logging.Abstractions;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Fake;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Core;
using OutlookMcp.Core.Clients;
using OutlookMcp.Core.Policy;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Pages;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Shell;
using OutlookMcp.Manager.Tray;
using OutlookMcp.Manager.Vacation;

namespace OutlookMcp.Screenshots;

/// <summary>
/// A Manager on a temporary folder with placeholder data only: user "Erika Beispiel", invitations of "Max Muster" and
/// "Anna Beispiel", a two-week vacation (category Ferien) starting next Monday, three earlier declines in the log.
/// Outlook is the in-memory fake adapter; nothing touches a real mailbox or a running Manager.
/// </summary>
internal sealed class Fixture : IAsyncDisposable
{
    private readonly string _dir;
    private readonly CancellationTokenSource _stop = new();
    private readonly FixedAdapterSource _source;

    private Fixture(string dir, UiDispatcher ui)
    {
        _dir = dir;
        Ui = ui;
        Settings = new SettingsStore(Path.Combine(dir, "settings.json"), TimeProvider.System);
        Settings.Load();
        Audit = new SqliteAuditLog(Path.Combine(dir, "audit.db"));
        Handled = new SqliteVacationHandledStore(Path.Combine(dir, "audit.db"));
        Approvals = new ApprovalService(ui, new ToastNotifier(NullLogger<ToastNotifier>.Instance), TimeProvider.System, NullLogger<ApprovalService>.Instance);
        var source = new FixedAdapterSource(new FakeOutlookAdapter(World()));
        _source = source;
        Health = new OutlookHealthMonitor(source, TimeProvider.System, NullLogger<OutlookHealthMonitor>.Instance);
        Vacation = new VacationDeclineService(source, Settings, Handled, Audit, Approvals, TimeProvider.System, NullLogger<VacationDeclineService>.Instance);
    }

    public UiDispatcher Ui { get; }

    public SettingsStore Settings { get; }

    public SqliteAuditLog Audit { get; }

    public SqliteVacationHandledStore Handled { get; }

    public ApprovalService Approvals { get; }

    public OutlookHealthMonitor Health { get; }

    public VacationDeclineService Vacation { get; }

    /// <summary>Next Monday, local midnight.</summary>
    public static DateTimeOffset VacationStart
    {
        get
        {
            var today = DateTime.Today;
            var days = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
            var monday = today.AddDays(days == 0 ? 7 : days);
            return new DateTimeOffset(monday, TimeZoneInfo.Local.GetUtcOffset(monday));
        }
    }

    public static async Task<Fixture> CreateAsync(UiDispatcher ui)
    {
        var dir = Path.Combine(Path.GetTempPath(), "outlookmcp-screenshots", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var fixture = new Fixture(dir, ui);
        fixture.Settings.Update(s =>
        {
            s.VacationDecline.Mode = VacationMode.ReportOnly;
            s.VacationDecline.Rules = [VacationRule.DefaultRule(), new VacationRule { Kind = VacationRuleKind.Tag, Value = "#ferien", AllDayOnly = true }];
        });
        await fixture.SeedLogAsync();

        await fixture.Health.StartAsync(fixture._stop.Token);
        await fixture.Vacation.StartAsync(fixture._stop.Token);
        fixture.Vacation.TriggerNow();
        await WaitAsync(() => fixture.Vacation.LastResult is not null && fixture.Health.State is not null, "first scan");
        return fixture;
    }

    public TrayViewModel Tray() => new(
        new AutostartManager(new MemoryAutostart()),
        new PipeServer(new PipeServerSettings("OutlookMcp-Screenshots-" + Guid.NewGuid().ToString("N"), "S-1-5-21-0"), new McpSession(new ToolRegistry()), NullLogger<PipeServer>.Instance),
        Approvals,
        Settings,
        new NoShutdown(),
        Ui,
        Environment,
        Health,
        Vacation,
        new NoWindow(),
        NullLogger<TrayViewModel>.Instance);

    /// <summary>The temporary folder of this run; pictures show placeholder paths instead (see <see cref="PlaceholderPaths"/>).</summary>
    public string Dir => _dir;

    /// <summary>Temporary paths and the placeholder paths a real user would see, longest first.</summary>
    public IReadOnlyList<(string From, string To)> PlaceholderPaths =>
    [
        (Path.Combine(_dir, "profile", "Roaming"), @"C:\Users\max.muster\AppData\Roaming"),
        (Path.Combine(_dir, "profile"), @"C:\Users\max.muster"),
        (Path.Combine(_dir, "settings"), @"C:\Users\max.muster\AppData\Roaming\OutlookMcp"),
        (Path.Combine(_dir, "data"), @"C:\Users\max.muster\AppData\Local\OutlookMcpData"),
    ];

    /// <summary>Placeholder install folder; first start, so the MCP clients page shows its welcome banner.</summary>
    public ManagerEnvironment Environment { get; } = new(@"C:\Users\max.muster\AppData\Local\OutlookMcp\current\OutlookMcpManager.exe", FirstStart: true);

    /// <summary>The main window's view model with every page, on the placeholder data.</summary>
    public MainViewModel Main()
    {
        var server = new PipeServer(new PipeServerSettings("OutlookMcp-Screenshots-" + Guid.NewGuid().ToString("N"), "S-1-5-21-0"), new McpSession(new ToolRegistry()), NullLogger<PipeServer>.Instance);
        var clientDir = Path.Combine(_dir, "profile");
        var clients = new ClientSetupService(new ClientEnvironment(Path.Combine(clientDir, "Roaming"), clientDir, Environment.BridgeExePath));
        clients.WriteClaudeDesktop();
        var updates = UpdateService.Create();
        var autostart = new AutostartManager(new MemoryAutostart());
        return new MainViewModel(
            new OverviewViewModel(Health, server, new McpSession(new ToolRegistry()), Approvals, Settings, Audit, _source, clients, Ui, TimeProvider.System, new NoWindowProvider()),
            new AccountsViewModel(Settings, _source, Health),
            new ClientsViewModel(clients, Environment),
            new PermissionsViewModel(Settings, new PolicyEngine(() => Settings.Current), Ui),
            new LogViewModel(Audit, TimeProvider.System),
            new VacationDeclineViewModel(Settings, Vacation, Ui, NullLogger.Instance),
            new SettingsViewModel(Settings, autostart, Environment, new AppPaths(Path.Combine(_dir, "settings"), Path.Combine(_dir, "data")), updates, Ui),
            updates,
            Environment,
            Ui);
    }

    public static async Task WaitAsync(Func<bool> condition, string what)
    {
        for (var i = 0; i < 200; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("Timed out waiting for " + what);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await Vacation.StopAsync(CancellationToken.None);
        await Health.StopAsync(CancellationToken.None);
        Vacation.Dispose();
        Health.Dispose();
        Audit.Dispose();
        Handled.Dispose();
        _stop.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static FakeWorld World()
    {
        var start = VacationStart;
        var world = new FakeWorld();
        var main = world.Add(new FakeAccount(new MailAccount("main", "Erika Beispiel", "erika.beispiel@example.com", AccountKind.Exchange, IsDefault: true)));
        main.Appointments.Add(new FakeAppointment
        {
            Subject = "Sommerferien", Start = start, End = start.AddDays(12), AllDay = true, Status = BusyStatus.OutOfOffice, Categories = ["Ferien"],
        });
        Invite(main, "Review Architektur", start.AddDays(2).AddHours(10), "Max Muster");
        Invite(main, "Kick-off Projekt X", start.AddDays(8).AddHours(9), "Max Muster");
        main.Appointments.Add(new FakeAppointment
        {
            Subject = "Weekly Team", Start = start.AddDays(-7).AddHours(9), End = start.AddDays(-7).AddHours(10), IsMeeting = true,
            UserIsOrganizer = false, Organizer = "Anna Beispiel", WeeklyOccurrences = 4,
        });
        main.Appointments.Add(new FakeAppointment
        {
            Subject = "Eigene Übergabe", Start = start.AddDays(-3).AddHours(14), End = start.AddDays(-3).AddHours(15), IsMeeting = true, Organizer = "Erika Beispiel",
            Attendees = [new Attendee("Max Muster", "max.muster@example.com", AttendeeType.Required, AttendeeResponse.Accepted)],
        });
        return world;
    }

    private static void Invite(FakeAccount account, string subject, DateTimeOffset start, string organizer) =>
        account.Appointments.Add(new FakeAppointment
        {
            Subject = subject, Start = start, End = start.AddHours(1), IsMeeting = true, UserIsOrganizer = false, Organizer = organizer,
            Body = "Agenda: Stand, offene Punkte, nächste Schritte.",
            Attendees = [new Attendee(organizer, "max.muster@example.com", AttendeeType.Required, AttendeeResponse.Organizer)],
        });

    private async Task SeedLogAsync()
    {
        var now = DateTimeOffset.Now;
        (string Subject, string Organizer, int HoursAgo)[] declines =
        [
            ("Planung Q3", "Max Muster", 3),
            ("Lieferantentermin", "Anna Beispiel", 26),
            ("Retro", "Max Muster", 50),
        ];
        (string Tool, string Client, string Result, ApprovalSource Approval, double HoursAgo)[] calls =
        [
            ("outlook_mail_list", "claude-code", "ok", ApprovalSource.Policy, 0.2),
            ("outlook_calendar_check_availability", "claude-code", "ok", ApprovalSource.Policy, 0.5),
            ("outlook_mail_send", "claude-code", "ok", ApprovalSource.User, 1),
            ("outlook_mail_delete", "Visual Studio Code", "DENIED_BY_USER", ApprovalSource.DeniedByUser, 2),
            ("outlook_calendar_list", "claude-ai", "OUTLOOK_NOT_RUNNING", ApprovalSource.Policy, 5),
        ];
        foreach (var (tool, client, result, approval, hours) in calls)
        {
            await Audit.WriteAsync(new AuditEntry(now.AddHours(-hours), client, tool, "{\"account\":\"erika.beispiel@example.com\"}", result, approval, 180), CancellationToken.None);
        }

        foreach (var (subject, organizer, hours) in declines)
        {
            var parameters = $$"""{"subject":"{{subject}}","organizer":"{{organizer}}","start":"{{now.AddDays(10):yyyy-MM-ddTHH:mm:sszzz}}","mode":"automatic","text_edited":false,"template":"default"}""";
            await Audit.WriteAsync(new AuditEntry(now.AddHours(-hours), VacationDeclineRunner.AuditClient, VacationDeclineRunner.AuditTool, parameters, "ok", ApprovalSource.Policy, 420), CancellationToken.None);
        }
    }

    private sealed class MemoryAutostart : IAutostartStore
    {
        private readonly Dictionary<string, string> _values = [];

        public string? Read(string name) => _values.TryGetValue(name, out var v) ? v : null;

        public void Write(string name, string value) => _values[name] = value;

        public void Delete(string name) => _values.Remove(name);
    }

    private sealed class NoWindow : IWindowService
    {
        public void Show(PageKey page)
        {
        }

        public void ShowVacationLog()
        {
        }
    }

    private sealed class NoWindowProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IWindowService) ? new NoWindow() : null;
    }

    private sealed class NoShutdown : IAppShutdown
    {
        public void Request()
        {
        }
    }
}
