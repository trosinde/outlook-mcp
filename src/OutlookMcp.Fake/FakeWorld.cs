using OutlookMcp.Core.Stores;

namespace OutlookMcp.Fake;

/// <summary>The data the fake adapter serves. Tests build it freely; <see cref="CreateDemo"/> is the default for process tests.</summary>
public sealed class FakeWorld
{
    public List<FakeAccount> Accounts { get; } = [];

    /// <summary>Free/busy of other people by address.</summary>
    public Dictionary<string, List<BusySlot>> FreeBusy { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>When set, every call fails with this code, e.g. to simulate a closed Outlook.</summary>
    public string? FailWith { get; set; }

    public FakeAccount Add(FakeAccount account)
    {
        Accounts.Add(account);
        return account;
    }

    public static FakeWorld CreateDemo(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var now = time.GetUtcNow();
        var world = new FakeWorld();

        var main = world.Add(new FakeAccount(new MailAccount("fake-main", "Postfach Test", "test@example.com", AccountKind.Exchange, IsDefault: true)));
        main.MasterCategories.Add(new Category("Kunde", "red", "Ctrl+F2", true, null));
        main.MasterCategories.Add(new Category("Intern", "blue", null, true, null));
        for (var i = 1; i <= 8; i++)
        {
            main.Mails.Add(new FakeMail
            {
                Folder = FakeAccount.Inbox,
                Subject = $"Anfrage {i}",
                From = new MailAddress($"Kunde {i}", $"kunde{i}@example.com"),
                To = [new MailAddress("Test", "test@example.com")],
                Received = now.AddHours(-i),
                IsRead = i > 2,
                Categories = i % 2 == 0 ? ["Kunde"] : i == 7 ? ["Alt"] : [],
                Body = $"<p>Hallo, das ist <b>Anfrage {i}</b>.</p>",
                BodyFormat = BodyFormat.Html,
            });
        }

        main.Mails.Add(new FakeMail { Folder = "Sent Items", Subject = "Antwort", Received = now.AddDays(-1), IsRead = true, Body = "Danke.", BodyFormat = BodyFormat.Text });

        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        main.Appointments.Add(new FakeAppointment { Subject = "Teamrunde", Start = today.AddDays(1).AddHours(9), End = today.AddDays(1).AddHours(10), IsMeeting = true, Organizer = "Test", WeeklyOccurrences = 3, Attendees = [new Attendee("Kollege", "kollege@example.com", AttendeeType.Required, AttendeeResponse.Accepted)] });
        main.Appointments.Add(new FakeAppointment { Subject = "Fokuszeit", Start = today.AddDays(2).AddHours(13), End = today.AddDays(2).AddHours(15), Status = BusyStatus.Busy });

        world.FreeBusy["kollege@example.com"] = [new BusySlot(today.AddDays(1).AddHours(10), today.AddDays(1).AddHours(12), BusyStatus.Busy)];

        world.Add(new FakeAccount(new MailAccount("fake-archive", "Archiv", null, AccountKind.DataFile, IsDefault: false)));
        var shared = world.Add(new FakeAccount(new MailAccount("fake-team", "Postfach Team", "team@example.com", AccountKind.Shared, IsDefault: false)));
        shared.Mails.Add(new FakeMail { Folder = FakeAccount.Inbox, Subject = "Geheim im Team", Received = now.AddHours(-1) });
        return world;
    }
}

public sealed class FakeAccount(MailAccount info)
{
    public const string Inbox = "Inbox";

    public MailAccount Info { get; } = info;

    public List<FakeMail> Mails { get; } = [];

    public List<Category> MasterCategories { get; } = [];

    public List<FakeAppointment> Appointments { get; } = [];
}

public sealed class FakeMail
{
    public string Id { get; init; } = "m-" + Guid.NewGuid().ToString("N");

    /// <summary>Folder path below the top folder, e.g. "Inbox" or "Inbox/Projekte".</summary>
    public string Folder { get; init; } = FakeAccount.Inbox;

    public string? Subject { get; init; }

    public MailAddress? From { get; init; }

    public IReadOnlyList<MailAddress> To { get; init; } = [];

    public IReadOnlyList<MailAddress> Cc { get; init; } = [];

    public DateTimeOffset? Received { get; init; }

    public bool IsRead { get; init; }

    public IReadOnlyList<string> Categories { get; init; } = [];

    public string Body { get; init; } = string.Empty;

    public BodyFormat BodyFormat { get; init; } = BodyFormat.Text;

    public IReadOnlyList<MailAttachment> Attachments { get; init; } = [];
}

public sealed class FakeAppointment
{
    public string Id { get; init; } = "a-" + Guid.NewGuid().ToString("N");

    public string Calendar { get; init; } = "Calendar";

    public string? Subject { get; init; }

    public DateTimeOffset Start { get; init; }

    public DateTimeOffset End { get; init; }

    public bool AllDay { get; init; }

    public string? Location { get; init; }

    public string? Organizer { get; init; }

    public bool IsMeeting { get; init; }

    /// <summary>1 = single appointment; more = weekly series with that many occurrences.</summary>
    public int WeeklyOccurrences { get; init; } = 1;

    public BusyStatus Status { get; init; } = BusyStatus.Busy;

    public IReadOnlyList<string> Categories { get; init; } = [];

    public IReadOnlyList<Attendee> Attendees { get; init; } = [];

    public string Body { get; init; } = string.Empty;
}
