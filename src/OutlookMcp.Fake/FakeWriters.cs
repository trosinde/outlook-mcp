using OutlookMcp.Core.Stores;

namespace OutlookMcp.Fake;

/// <summary>Changing operations of the fake adapter. "Sent" things go to <see cref="FakeWorld.Outbox"/> and Sent Items.</summary>
public sealed partial class FakeOutlookAdapter : IMailWriter, ICalendarWriter
{
    public IMailWriter MailWriter => this;

    public ICalendarWriter CalendarWriter => this;

    public Task<string> CreateDraftAsync(MailDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        Guard();
        var (account, mail) = draft.ReplyToId is { } replyTo ? FindMail(replyTo) : (Account(draft.AccountId), null);
        var created = new FakeMail
        {
            Folder = "Drafts",
            Subject = mail is null ? draft.Subject : "AW: " + mail.Subject,
            To = mail is null ? [.. draft.To.Select(a => new MailAddress(null, a))] : [mail.From ?? new MailAddress(null, null)],
            Cc = [.. draft.Cc.Select(a => new MailAddress(null, a))],
            Body = mail is null ? draft.BodyHtml : draft.BodyHtml + "<hr>" + mail.Body,
            BodyFormat = BodyFormat.Html,
            IsRead = true,
        };
        account.Mails.Add(created);
        return Task.FromResult(created.Id);
    }

    Task<IReadOnlyList<string>> IMailWriter.SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken)
    {
        Guard();
        var (_, mail) = FindMail(id);
        mail.Categories = Change(mail.Categories, add, remove);
        mail.Touch();
        return Task.FromResult(mail.Categories);
    }

    public Task SetFollowUpAsync(string id, FollowUp flag, CancellationToken cancellationToken)
    {
        Guard();
        var mail = FindMail(id).Mail;
        mail.FollowUp = flag;
        mail.Touch();
        return Task.CompletedTask;
    }

    public Task ClearFollowUpAsync(string id, CancellationToken cancellationToken)
    {
        Guard();
        var mail = FindMail(id).Mail;
        mail.FollowUp = null;
        mail.Touch();
        return Task.CompletedTask;
    }

    public Task<SentInfo> SendAsync(MailDraft mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);
        Guard();
        var account = Account(mail.AccountId);
        account.Mails.Add(new FakeMail { Folder = "Sent Items", Subject = mail.Subject, Body = mail.BodyHtml, BodyFormat = BodyFormat.Html, IsRead = true, Received = DateTimeOffset.UtcNow });
        World.Outbox.Add($"mail:{mail.Subject}");
        return Task.FromResult(new SentInfo(account.Info.Id, account.Info.EmailAddress));
    }

    public Task<SentInfo> ReplyAsync(string id, string bodyHtml, bool replyAll, CancellationToken cancellationToken)
    {
        Guard();
        var (account, mail) = FindMail(id);
        account.Mails.Add(new FakeMail
        {
            Folder = "Sent Items", Subject = "AW: " + mail.Subject, Body = bodyHtml, BodyFormat = BodyFormat.Html, IsRead = true,
            Received = DateTimeOffset.UtcNow, ConversationId = mail.ConversationId,
        });
        World.Outbox.Add($"reply:{mail.Subject}");
        return Task.FromResult(new SentInfo(account.Info.Id, account.Info.EmailAddress));
    }

    Task IMailWriter.DeleteAsync(string id, CancellationToken cancellationToken)
    {
        Guard();
        FindMail(id).Mail.Folder = "Deleted Items";
        return Task.CompletedTask;
    }

    public Task<string> CreateAsync(AppointmentDraft appointment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        Guard();
        var account = Account(appointment.AccountId);
        var created = new FakeAppointment
        {
            Calendar = appointment.Calendar ?? "Calendar",
            Subject = appointment.Subject,
            Start = appointment.Start,
            End = appointment.End,
            AllDay = appointment.AllDay,
            Location = appointment.Location,
            Body = appointment.Body,
            Status = appointment.BusyStatus,
            Categories = appointment.Categories,
            IsMeeting = appointment.Mode != MeetingMode.Appointment,
            Organizer = account.Info.DisplayName,
            Attendees =
            [
                .. appointment.Required.Select(a => new Attendee(null, a, AttendeeType.Required, AttendeeResponse.None)),
                .. appointment.Optional.Select(a => new Attendee(null, a, AttendeeType.Optional, AttendeeResponse.None)),
            ],
        };
        account.Appointments.Add(created);
        if (appointment.Mode == MeetingMode.Send)
        {
            World.Outbox.Add($"invitation:{appointment.Subject}");
        }

        return Task.FromResult(created.Id);
    }

    Task<IReadOnlyList<string>> ICalendarWriter.SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken)
    {
        Guard();
        var appointment = FindAppointment(id).Appointment;
        appointment.Categories = Change(appointment.Categories, add, remove);
        return Task.FromResult(appointment.Categories);
    }

    public Task UpdateAsync(string id, AppointmentChange change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        Guard();
        var a = FindAppointment(id).Appointment;
        var duration = a.End - a.Start;
        a.Subject = change.Subject ?? a.Subject;
        a.Start = change.Start ?? a.Start;
        a.End = change.End ?? (change.Start is not null ? a.Start + duration : a.End);
        a.Location = change.Location ?? a.Location;
        a.Body = change.Body ?? a.Body;
        a.Status = change.BusyStatus ?? a.Status;
        if (a.IsMeeting && a.Attendees.Any(x => x.Response != AttendeeResponse.Organizer))
        {
            World.Outbox.Add($"update:{a.Subject}");
        }

        return Task.CompletedTask;
    }

    public Task CancelAsync(string id, string? message, CancellationToken cancellationToken)
    {
        Guard();
        var (account, appointment) = FindAppointment(id);
        account.Appointments.Remove(appointment);
        World.Outbox.Add($"cancel:{appointment.Subject}");
        return Task.CompletedTask;
    }

    public Task DeclineAsync(string id, string? message, bool sendResponse, CancellationToken cancellationToken)
    {
        Guard();
        if (World.FailDeclineWith is { } code)
        {
            throw new OutlookException(code, "Decline failed.");
        }

        var (account, appointment) = FindAppointment(id);
        RemoveOccurrenceOrItem(account, appointment, id);
        if (sendResponse)
        {
            World.Outbox.Add($"decline:{appointment.Subject}");
            World.DeclineResponses.Add((id, message));
        }

        return Task.CompletedTask;
    }

    Task ICalendarWriter.DeleteAsync(string id, CancellationToken cancellationToken)
    {
        Guard();
        var (account, appointment) = FindAppointment(id);
        account.Appointments.Remove(appointment);
        return Task.CompletedTask;
    }

    private (FakeAccount Account, FakeMail Mail) FindMail(string id)
    {
        foreach (var account in World.Accounts)
        {
            if (account.Mails.FirstOrDefault(m => m.Id == id) is { } mail)
            {
                return (account, mail);
            }
        }

        throw OutlookException.NotFound("Mail");
    }

    /// <summary>Occurrence ids ("id#n") address their series in the fake.</summary>
    /// <summary>An occurrence id ("series#week") removes only that occurrence, like Outlook's exception.</summary>
    private static void RemoveOccurrenceOrItem(FakeAccount account, FakeAppointment appointment, string id)
    {
        var hash = id.IndexOf('#', StringComparison.Ordinal);
        if (hash > 0 && int.TryParse(id[(hash + 1)..], System.Globalization.CultureInfo.InvariantCulture, out var week))
        {
            appointment.RemovedOccurrences.Add(week);
            if (appointment.RemovedOccurrences.Count < appointment.WeeklyOccurrences)
            {
                return;
            }
        }

        account.Appointments.Remove(appointment);
    }

    private (FakeAccount Account, FakeAppointment Appointment) FindAppointment(string id)
    {
        var seriesId = id.Split('#')[0];
        foreach (var account in World.Accounts)
        {
            if (account.Appointments.FirstOrDefault(a => a.Id == seriesId) is { } appointment)
            {
                return (account, appointment);
            }
        }

        throw OutlookException.NotFound("Appointment");
    }

    private static List<string> Change(IReadOnlyList<string> current, IReadOnlyList<string> add, IReadOnlyList<string> remove) =>
        [.. current.Where(c => !remove.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Concat(add.Where(a => !current.Contains(a, StringComparer.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}
