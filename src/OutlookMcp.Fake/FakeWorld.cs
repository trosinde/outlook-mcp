using OutlookMcp.Core.Stores;

namespace OutlookMcp.Fake;

/// <summary>The data the fake adapter serves. Tests build it freely; <see cref="CreateDemo"/> is the default for process tests.</summary>
public sealed class FakeWorld
{
    /// <summary>Attachment of the demo mail "Anfrage 1".</summary>
    public const string DemoAttachment = "angebot.txt";

    public const string DemoAttachmentText = "Angebot 4711: 3 Waagen, Lieferung bis Ende Monat.";

    public List<FakeAccount> Accounts { get; } = [];

    /// <summary>Free/busy of other people by address.</summary>
    public Dictionary<string, List<BusySlot>> FreeBusy { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Everything the fake "sent": mails, replies, invitations, cancellations, declines.</summary>
    public List<string> Outbox { get; } = [];

    /// <summary>Text of each decline response sent, by occurrence id (the vacation helper puts its text here).</summary>
    public List<(string Id, string? Message)> DeclineResponses { get; } = [];

    /// <summary>When set, every call fails with this code, e.g. to simulate a closed Outlook.</summary>
    public string? FailWith { get; set; }

    /// <summary>When set, only DeclineAsync fails with this code (e.g. SECURITY_PROMPT while sending).</summary>
    public string? FailDeclineWith { get; set; }

    /// <summary>Health state reported by GetStatusAsync when <see cref="FailWith"/> is not set.</summary>
    public AdapterState State { get; set; } = AdapterState.Ready;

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
                ConversationId = $"C0NV{i:D2}",
                Attachments = i == 1 ? [new MailAttachment(DemoAttachment, DemoAttachmentText.Length)] : [],
                AttachmentContent = i == 1 ? new(StringComparer.OrdinalIgnoreCase) { [DemoAttachment] = System.Text.Encoding.UTF8.GetBytes(DemoAttachmentText) } : [],
            });
        }

        main.Mails.Add(new FakeMail { Folder = "Sent Items", Subject = "Antwort", Received = now.AddDays(-1), IsRead = true, Body = "Danke.", BodyFormat = BodyFormat.Text });

        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        main.Appointments.Add(new FakeAppointment { Subject = "Teamrunde", Start = today.AddDays(1).AddHours(9), End = today.AddDays(1).AddHours(10), IsMeeting = true, Organizer = "Test", WeeklyOccurrences = 3, Attendees = [new Attendee("Kollege", "kollege@example.com", AttendeeType.Required, AttendeeResponse.Accepted)] });
        main.Appointments.Add(new FakeAppointment { Subject = "Fokuszeit", Start = today.AddDays(2).AddHours(13), End = today.AddDays(2).AddHours(15), Status = BusyStatus.Busy });
        main.Appointments.Add(new FakeAppointment
        {
            Subject = "Einladung Kunde", Start = today.AddDays(3).AddHours(14), End = today.AddDays(3).AddHours(15), IsMeeting = true,
            UserIsOrganizer = false, Organizer = "Kunde 1",
            Attendees = [new Attendee("Kunde 1", "kunde1@example.com", AttendeeType.Required, AttendeeResponse.Organizer)],
        });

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
    public string Folder { get; set; } = FakeAccount.Inbox;

    public string? Subject { get; init; }

    public MailAddress? From { get; init; }

    public IReadOnlyList<MailAddress> To { get; init; } = [];

    public IReadOnlyList<MailAddress> Cc { get; init; } = [];

    public DateTimeOffset? Received { get; init; }

    public bool IsRead { get; set; }

    public IReadOnlyList<string> Categories { get; set; } = [];

    public string Body { get; set; } = string.Empty;

    public BodyFormat BodyFormat { get; set; } = BodyFormat.Text;

    public IReadOnlyList<MailAttachment> Attachments { get; init; } = [];

    /// <summary>Content of attachments by name; an attachment without content is saved as <see cref="MailAttachment.Size"/> zero bytes.</summary>
    public Dictionary<string, byte[]> AttachmentContent { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public FollowUp? FollowUp { get; set; }

    /// <summary>Thread id like Outlook's ConversationID; replies share it.</summary>
    public string? ConversationId { get; set; }

    /// <summary>Last change; raised by every change through the fake writers. Default: the received time.</summary>
    public DateTimeOffset? LastModified { get; set; }

    /// <summary>Raises <see cref="LastModified"/> strictly, even when two changes fall on the same clock tick.</summary>
    public void Touch()
    {
        var now = DateTimeOffset.UtcNow;
        var before = LastModified ?? Received ?? DateTimeOffset.MinValue;
        LastModified = now > before ? now : before.AddTicks(1);
    }
}

public sealed class FakeAppointment
{
    public string Id { get; init; } = "a-" + Guid.NewGuid().ToString("N");

    public string Calendar { get; init; } = "Calendar";

    public string? Subject { get; set; }

    public DateTimeOffset Start { get; set; }

    public DateTimeOffset End { get; set; }

    public bool AllDay { get; init; }

    public string? Location { get; set; }

    public string? Organizer { get; init; }

    /// <summary>Organizer's names as the directory would give them.</summary>
    public PersonName? OrganizerName { get; init; }

    /// <summary>The organizer cancelled the meeting (Outlook: received and cancelled).</summary>
    public bool IsCanceled { get; init; }

    public bool IsMeeting { get; init; }

    /// <summary>False for invitations from someone else.</summary>
    public bool UserIsOrganizer { get; init; } = true;

    /// <summary>1 = single appointment; more = weekly series with that many occurrences.</summary>
    public int WeeklyOccurrences { get; init; } = 1;

    /// <summary>Weeks of a series that were declined or deleted alone; they are no longer listed.</summary>
    public HashSet<int> RemovedOccurrences { get; } = [];

    /// <summary>The user's answer to an invitation of someone else.</summary>
    public AttendeeResponse MyResponse { get; set; } = AttendeeResponse.Accepted;

    public BusyStatus Status { get; set; } = BusyStatus.Busy;

    public IReadOnlyList<string> Categories { get; set; } = [];

    public IReadOnlyList<Attendee> Attendees { get; set; } = [];

    public string Body { get; set; } = string.Empty;
}
