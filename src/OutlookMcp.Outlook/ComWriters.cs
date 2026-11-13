using System.Globalization;
using System.Runtime.InteropServices;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>
/// Changing mail operations over COM. Sending goes through Outlook's own Send, so the Object Model Guard
/// may ask or refuse; that surfaces as SECURITY_PROMPT (decision 0010).
/// </summary>
internal sealed class ComMailWriter(OutlookConnection outlook) : IMailWriter
{
    public Task<string> CreateDraftAsync(MailDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic mail = draft.ReplyToId is { } replyTo ? Reply(session, scope, replyTo, draft.BodyHtml, draft.ReplyAll) : NewMail(session, scope, draft);
            mail.Save();
            dynamic parent = scope.Track(mail.Parent);
            return OutlookIds.Item((string)parent.StoreID, (string)mail.EntryID);
        }, cancellationToken);
    }

    public Task<IReadOnlyList<string>> SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken) =>
        outlook.RunAsync<IReadOnlyList<string>>(session =>
        {
            using var scope = new ComScope();
            dynamic mail = Open(session, scope, id);
            var categories = Categories.Change((string)mail.Categories, add, remove);
            mail.Categories = Categories.Join(categories);
            mail.Save();
            return categories;
        }, cancellationToken);

    public Task SetFollowUpAsync(string id, FollowUp flag, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic mail = Open(session, scope, id);
            // OlMarkInterval: today 0, tomorrow 1, this week 2, next week 3, no date 4.
            mail.MarkAsTask(flag.Kind switch
            {
                FollowUpKind.Today => 0,
                FollowUpKind.Tomorrow => 1,
                FollowUpKind.ThisWeek => 2,
                FollowUpKind.NextWeek => 3,
                _ => 4,
            });
            if (flag is { Kind: FollowUpKind.Date, Due: { } due })
            {
                var date = due.ToDateTime(TimeOnly.MinValue);
                mail.TaskStartDate = date;
                mail.TaskDueDate = date;
            }

            mail.Save();
            return true;
        }, cancellationToken);
    }

    public Task ClearFollowUpAsync(string id, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic mail = Open(session, scope, id);
            mail.ClearTaskFlag();
            mail.Save();
            return true;
        }, cancellationToken);

    public Task<SentInfo> SendAsync(MailDraft mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic item = NewMail(session, scope, mail);
            var from = SenderAddress(session, scope, mail.AccountId);
            item.Send();
            return new SentInfo(mail.AccountId ?? string.Empty, from);
        }, cancellationToken);
    }

    public Task<SentInfo> ReplyAsync(string id, string bodyHtml, bool replyAll, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic reply = Reply(session, scope, id, bodyHtml, replyAll);
            reply.Send();
            var storeId = OutlookIds.TryParseItem(id, out var s, out _, out _) ? s : string.Empty;
            return new SentInfo(OutlookIds.Account(storeId), null);
        }, cancellationToken);

    public Task DeleteAsync(string id, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic mail = Open(session, scope, id);
            mail.Delete(); // moves to Deleted Items
            return true;
        }, cancellationToken);

    private static dynamic Open(dynamic session, ComScope scope, string id) =>
        OutlookIds.TryParseItem(id, out var storeId, out var entryId, out _)
            ? ComMailStore.Item(session, scope, entryId, storeId, "Mail")
            : throw OutlookException.NotFound("Mail");

    /// <summary>New mail in the drafts folder of the chosen account, sending from that account.</summary>
    private static dynamic NewMail(dynamic session, ComScope scope, MailDraft draft)
    {
        dynamic store = OutlookFolders.Store(session, scope, draft.AccountId);
        dynamic drafts = OutlookFolders.Default(store, scope, 16, "drafts"); // olFolderDrafts
        dynamic items = scope.Track(drafts.Items);
        dynamic mail = scope.Track(items.Add("IPM.Note"));
        mail.Subject = draft.Subject ?? string.Empty;
        mail.HTMLBody = Wrap(draft.BodyHtml);
        AddRecipients(mail, scope, draft.To, 1);
        AddRecipients(mail, scope, draft.Cc, 2);
        AddRecipients(mail, scope, draft.Bcc, 3);
        if (Account(session, scope, (string)store.StoreID) is { } account)
        {
            mail.SendUsingAccount = account;
        }

        return mail;
    }

    private static dynamic Reply(dynamic session, ComScope scope, string id, string bodyHtml, bool replyAll)
    {
        dynamic original = Open(session, scope, id);
        dynamic reply = scope.Track(replyAll ? original.ReplyAll() : original.Reply());
        reply.HTMLBody = InsertAtTop((string)reply.HTMLBody, bodyHtml);
        return reply;
    }

    private static void AddRecipients(dynamic mail, ComScope scope, IReadOnlyList<string> addresses, int type)
    {
        if (addresses.Count == 0)
        {
            return;
        }

        dynamic recipients = scope.Track(mail.Recipients);
        foreach (var address in addresses)
        {
            dynamic recipient = scope.Track(recipients.Add(address));
            recipient.Type = type; // olTo 1, olCC 2, olBCC 3
        }
    }

    private static dynamic? Account(dynamic session, ComScope scope, string storeId)
    {
        dynamic accounts = scope.Track(session.Accounts);
        for (var i = 1; i <= (int)accounts.Count; i++)
        {
            dynamic account = scope.Track(accounts.Item(i));
            try
            {
                dynamic delivery = scope.Track(account.DeliveryStore);
                if (string.Equals((string)delivery.StoreID, storeId, StringComparison.OrdinalIgnoreCase))
                {
                    return account;
                }
            }
            catch (COMException)
            {
                // account without delivery store
            }
        }

        return null;
    }

    private static string? SenderAddress(dynamic session, ComScope scope, string? accountId)
    {
        dynamic store = OutlookFolders.Store(session, scope, accountId);
        return Account(session, scope, (string)store.StoreID) is { } account ? (string)account.SmtpAddress : null;
    }

    private static string Wrap(string bodyHtml) => $"<html><body>{bodyHtml}</body></html>";

    /// <summary>The new text goes right after &lt;body&gt;, above Outlook's quoted history.</summary>
    internal static string InsertAtTop(string html, string bodyHtml)
    {
        var start = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        var end = start < 0 ? -1 : html.IndexOf('>', start);
        return end < 0 ? bodyHtml + html : html[..(end + 1)] + bodyHtml + html[(end + 1)..];
    }
}

/// <summary>Changing calendar operations over COM.</summary>
internal sealed class ComCalendarWriter(OutlookConnection outlook) : ICalendarWriter
{
    public Task<string> CreateAsync(AppointmentDraft appointment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic store = OutlookFolders.Store(session, scope, appointment.AccountId);
            dynamic folder = appointment.Calendar is null
                ? OutlookFolders.Default(store, scope, OutlookFolders.CalendarFolder, "calendar")
                : OutlookFolders.Folder(store, scope, appointment.Calendar);
            dynamic items = scope.Track(folder.Items);
            dynamic item = scope.Track(items.Add("IPM.Appointment"));
            item.Subject = appointment.Subject;
            item.AllDayEvent = appointment.AllDay;
            // Local times: StartUTC cannot be set on new items (decision 0012).
            item.Start = Local(appointment.Start);
            item.End = Local(appointment.End);
            item.Location = appointment.Location ?? string.Empty;
            item.Body = appointment.Body;
            item.BusyStatus = Busy(appointment.BusyStatus);
            item.Categories = Categories.Join(appointment.Categories);
            if (appointment.ReminderMinutes is { } minutes)
            {
                item.ReminderSet = minutes > 0;
                item.ReminderMinutesBeforeStart = minutes;
            }

            if (appointment.Mode != MeetingMode.Appointment)
            {
                item.MeetingStatus = 1; // olMeeting
                dynamic recipients = scope.Track(item.Recipients);
                foreach (var (address, type) in appointment.Required.Select(a => (a, 1)).Concat(appointment.Optional.Select(a => (a, 2))))
                {
                    dynamic recipient = scope.Track(recipients.Add(address));
                    recipient.Type = type; // olRequired 1, olOptional 2
                }
            }

            item.Save();
            if (appointment.Mode == MeetingMode.Send)
            {
                item.Send();
            }

            return OutlookIds.Item((string)store.StoreID, (string)item.EntryID);
        }, cancellationToken);
    }

    public Task<IReadOnlyList<string>> SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken) =>
        outlook.RunAsync<IReadOnlyList<string>>(session =>
        {
            using var scope = new ComScope();
            dynamic item = ComCalendarStore.Open(session, scope, id);
            var categories = Categories.Change((string)item.Categories, add, remove);
            item.Categories = Categories.Join(categories);
            item.Save();
            return categories;
        }, cancellationToken);

    public Task UpdateAsync(string id, AppointmentChange change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic item = ComCalendarStore.Open(session, scope, id);
            if (change.Subject is not null)
            {
                item.Subject = change.Subject;
            }

            if (change.Start is { } start)
            {
                var duration = (DateTime)item.End - (DateTime)item.Start;
                item.Start = Local(start);
                item.End = change.End is { } e ? Local(e) : Local(start) + duration;
            }
            else if (change.End is { } end)
            {
                item.End = Local(end);
            }

            if (change.Location is not null)
            {
                item.Location = change.Location;
            }

            if (change.Body is not null)
            {
                item.Body = change.Body;
            }

            if (change.BusyStatus is { } busy)
            {
                item.BusyStatus = Busy(busy);
            }

            item.Save();
            dynamic recipients = scope.Track(item.Recipients);
            if ((int)item.MeetingStatus == 1 && (int)recipients.Count > 0)
            {
                item.Send(); // the organizer's update reaches the attendees
            }

            return true;
        }, cancellationToken);
    }

    public Task CancelAsync(string id, string? message, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic item = ComCalendarStore.Open(session, scope, id);
            item.MeetingStatus = 5; // olMeetingCanceled
            if (!string.IsNullOrWhiteSpace(message))
            {
                item.Body = message + Environment.NewLine + Environment.NewLine + (string)item.Body;
            }

            item.Send();
            item.Delete();
            return true;
        }, cancellationToken);

    public Task DeclineAsync(string id, string? message, bool sendResponse, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic item = ComCalendarStore.Open(session, scope, id);
            dynamic? response = scope.Track(item.Respond(4, true)); // olMeetingDeclined, no UI
            if (response is not null)
            {
                if (sendResponse)
                {
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        response.Body = message;
                    }

                    response.Send();
                }
                else
                {
                    response.Delete();
                }
            }

            try
            {
                item.Delete();
            }
            catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex))
            {
                // Outlook already removed the declined meeting.
            }

            return true;
        }, cancellationToken);

    public Task DeleteAsync(string id, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic item = ComCalendarStore.Open(session, scope, id);
            item.Delete();
            return true;
        }, cancellationToken);

    private static DateTime Local(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, TimeZoneInfo.Local).DateTime;

    private static int Busy(BusyStatus status) => status switch
    {
        BusyStatus.Free => 0,
        BusyStatus.Tentative => 1,
        BusyStatus.OutOfOffice => 3,
        BusyStatus.WorkingElsewhere => 4,
        _ => 2,
    };
}

/// <summary>Outlook keeps categories as one string joined by the list separator.</summary>
internal static class Categories
{
    public static List<string> Change(string? current, IReadOnlyList<string> add, IReadOnlyList<string> remove)
    {
        var now = OutlookFolders.SplitCategories(current);
        return [.. now.Where(c => !remove.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Concat(add.Where(a => !now.Contains(a, StringComparer.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static string Join(IReadOnlyList<string> categories) =>
        string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator + " ", categories);
}
