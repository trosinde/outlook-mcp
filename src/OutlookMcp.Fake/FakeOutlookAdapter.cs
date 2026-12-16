using OutlookMcp.Core;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Fake;

/// <summary>In-memory adapter. Passes the same contract tests as the COM adapter.</summary>
public sealed partial class FakeOutlookAdapter(FakeWorld world) : IOutlookAdapter, IMailStore, ICategoryStore, ICalendarStore
{
    private static readonly Dictionary<string, string> WellKnown = new(StringComparer.OrdinalIgnoreCase)
    {
        ["inbox"] = FakeAccount.Inbox,
        ["sent"] = "Sent Items",
        ["drafts"] = "Drafts",
        ["deleted"] = "Deleted Items",
        ["junk"] = "Junk Email",
        ["outbox"] = "Outbox",
    };

    public FakeWorld World { get; } = world;

    public string Name => "fake";

    public AdapterCapabilities Capabilities => AdapterCapabilities.All;

    public IMailStore Mail => this;

    public ICategoryStore Categories => this;

    public ICalendarStore Calendar => this;

    public Task<AdapterStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(World.FailWith is { } code
            ? AdapterStatus.FromError(code, "Outlook is not available.")
            : World.State == AdapterState.Ready ? AdapterStatus.Ready : new AdapterStatus(World.State));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public Task<IReadOnlyList<MailAccount>> ListAccountsAsync(CancellationToken cancellationToken)
    {
        Guard();
        return Task.FromResult<IReadOnlyList<MailAccount>>([.. World.Accounts.Select(a => a.Info)]);
    }

    public Task<Page<MailSummary>> ListAsync(MailQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Guard();
        var account = Account(query.AccountId);
        var folder = FolderOf(account, query.Folder);
        var hits = account.Mails.Where(m => Same(m.Folder, folder))
            .Where(m => query.Category is null || m.Categories.Contains(query.Category, StringComparer.OrdinalIgnoreCase))
            .Where(m => !query.UnreadOnly || !m.IsRead)
            .Where(m => query.ReceivedFrom is null || m.Received >= query.ReceivedFrom)
            .Where(m => query.ReceivedUntil is null || m.Received < query.ReceivedUntil)
            .Where(m => query.SubjectContains is null || (m.Subject ?? "").Contains(query.SubjectContains, StringComparison.OrdinalIgnoreCase))
            .Where(m => query.FromContains is null
                || (m.From?.Name ?? "").Contains(query.FromContains, StringComparison.OrdinalIgnoreCase)
                || (m.From?.Address ?? "").Contains(query.FromContains, StringComparison.OrdinalIgnoreCase));
        hits = query.Sort == MailSort.ReceivedAscending
            ? hits.OrderBy(m => m.Received ?? DateTimeOffset.MaxValue)
            : hits.OrderByDescending(m => m.Received ?? DateTimeOffset.MinValue);

        var window = hits.Skip(query.Offset).Take(query.Limit + 1).ToList();
        return Task.FromResult(new Page<MailSummary>(
            [.. window.Take(query.Limit).Select(m => Summary(account, m))], window.Count > query.Limit));
    }

    public Task<MailMessage> GetAsync(string id, CancellationToken cancellationToken)
    {
        Guard();
        foreach (var account in World.Accounts)
        {
            if (account.Mails.FirstOrDefault(m => m.Id == id) is { } m)
            {
                return Task.FromResult(new MailMessage(Summary(account, m), m.To, m.Cc, m.Body, m.BodyFormat, m.Attachments, m.Subject, "normal"));
            }
        }

        throw OutlookException.NotFound("Mail");
    }

    public async Task SaveAttachmentsAsync(string id, IReadOnlyList<AttachmentTarget> targets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(targets);
        Guard();
        var (_, mail) = FindMail(id);
        foreach (var target in targets)
        {
            if (target.Index < 0 || target.Index >= mail.Attachments.Count)
            {
                throw OutlookException.NotFound("Attachment");
            }

            var attachment = mail.Attachments[target.Index];
            var bytes = mail.AttachmentContent.TryGetValue(attachment.Name, out var content) ? content : new byte[attachment.Size];
            var file = new FileStream(target.Path, FileMode.CreateNew, FileAccess.Write);
            await using (file.ConfigureAwait(false))
            {
                await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public Task<IReadOnlyList<Category>> ListAsync(string? accountId, string? folder, bool includeCounts, CancellationToken cancellationToken)
    {
        Guard();
        var account = Account(accountId);
        var path = FolderOf(account, folder ?? "inbox");
        var mails = account.Mails.Where(m => Same(m.Folder, path)).ToList();
        int Count(string name) => mails.Count(m => m.Categories.Contains(name, StringComparer.OrdinalIgnoreCase));

        var result = account.MasterCategories
            .Select(c => c with { InMasterList = true, InboxCount = includeCounts ? Count(c.Name) : null })
            .ToList();
        var orphans = mails.SelectMany(m => m.Categories)
            .Where(n => !account.MasterCategories.Any(c => string.Equals(c.Name, n, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        result.AddRange(orphans.Select(n => new Category(n, "none", null, false, includeCounts ? Count(n) : null)));
        return Task.FromResult<IReadOnlyList<Category>>(result);
    }

    public Task<Page<CalendarItemSummary>> ListAsync(CalendarQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Guard();
        var account = Account(query.AccountId);
        var calendar = query.Calendar ?? "Calendar";
        if (!account.Appointments.Any(a => Same(a.Calendar, calendar)) && query.Calendar is not null)
        {
            throw OutlookException.NotFound($"Calendar '{calendar}'");
        }

        var items = Occurrences(account)
            .Where(o => Same(o.Source.Calendar, calendar) && o.Summary.Start < query.End && o.Summary.End > query.Start)
            .Select(o => o.Summary)
            .OrderBy(s => s.Start)
            .Skip(query.Offset)
            .Take(query.Limit + 1)
            .ToList();
        return Task.FromResult(new Page<CalendarItemSummary>([.. items.Take(query.Limit)], items.Count > query.Limit));
    }

    Task<CalendarItem> ICalendarStore.GetAsync(string id, CancellationToken cancellationToken)
    {
        Guard();
        foreach (var account in World.Accounts)
        {
            if (Occurrences(account).FirstOrDefault(o => o.Summary.Id == id) is { Source: not null } hit)
            {
                return Task.FromResult(new CalendarItem(
                    hit.Summary, hit.Source.Attendees, hit.Source.Body, BodyFormat.Text, hit.Source.UserIsOrganizer,
                    hit.Source.UserIsOrganizer ? AttendeeResponse.Organizer : hit.Source.MyResponse,
                    hit.Source.OrganizerName, hit.Source.IsCanceled));
            }
        }

        throw OutlookException.NotFound("Appointment");
    }

    public Task<IReadOnlyList<AttendeeAvailability>> GetAvailabilityAsync(AvailabilityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Guard();
        return Task.FromResult<IReadOnlyList<AttendeeAvailability>>([.. query.Attendees.Select(a =>
            World.FreeBusy.TryGetValue(a, out var slots)
                ? new AttendeeAvailability(a, true, [.. slots.Where(s => s.Start < query.End && s.End > query.Start)])
                : new AttendeeAvailability(a, false, []))]);
    }

    private static IEnumerable<(FakeAppointment Source, CalendarItemSummary Summary)> Occurrences(FakeAccount account)
    {
        foreach (var a in account.Appointments)
        {
            for (var week = 0; week < Math.Max(1, a.WeeklyOccurrences); week++)
            {
                if (a.RemovedOccurrences.Contains(week))
                {
                    continue;
                }

                var shift = TimeSpan.FromDays(7 * week);
                var id = a.WeeklyOccurrences > 1 ? $"{a.Id}#{week}" : a.Id;
                yield return (a, new CalendarItemSummary(
                    id, account.Info.Id, a.Subject, a.Start + shift, a.End + shift, a.AllDay, a.Location, a.Organizer,
                    a.IsMeeting, a.WeeklyOccurrences > 1, a.Status, a.Categories));
            }
        }
    }

    private static MailSummary Summary(FakeAccount account, FakeMail m) =>
        new(m.Id, account.Info.Id, m.Subject, m.From, m.Received, m.IsRead, m.Categories, m.Attachments.Count > 0,
            m.ConversationId, m.LastModified ?? m.Received);

    private FakeAccount Account(string? id) =>
        (id is null ? World.Accounts.FirstOrDefault(a => a.Info.IsDefault) : World.Accounts.FirstOrDefault(a => a.Info.Id == id))
        ?? throw OutlookException.NotFound("Account");

    private static string FolderOf(FakeAccount account, string folder)
    {
        var path = WellKnown.TryGetValue(folder, out var known) ? known : folder.Trim('/');
        return account.Mails.Any(m => Same(m.Folder, path)) || WellKnown.Values.Any(v => Same(v, path))
            ? path
            : throw OutlookException.NotFound($"Folder '{folder}'");
    }

    private static bool Same(string a, string b) => string.Equals(a.Trim('/'), b.Trim('/'), StringComparison.OrdinalIgnoreCase);

    private void Guard()
    {
        if (World.FailWith is { } code)
        {
            throw new OutlookException(code, code == ErrorCodes.OutlookNotRunning ? "Outlook is not running." : "Outlook is not available.");
        }
    }
}

/// <summary>Entry point the manager finds when OUTLOOKMCP_ADAPTER=fake.</summary>
public sealed class FakeAdapterFactory : IOutlookAdapterFactory
{
    public IOutlookAdapter Create(AdapterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new FakeOutlookAdapter(FakeWorld.CreateDemo(context.Time));
    }
}
