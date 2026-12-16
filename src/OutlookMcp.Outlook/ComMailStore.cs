using System.Globalization;
using System.Runtime.InteropServices;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>Mail and categories over COM. Lists use Folder.GetTable with DASL filters (decision 0010, performance).</summary>
internal sealed class ComMailStore(OutlookConnection outlook) : IMailStore, ICategoryStore
{
    private const string Received = "urn:schemas:httpmail:datereceived";
    private const string Keywords = "urn:schemas-microsoft-com:office:office#Keywords";
    private const string SenderSmtp = "http://schemas.microsoft.com/mapi/proptag/0x5D01001F";
    private const string HasAttachment = "urn:schemas:httpmail:hasattachment";
    private const string SmtpAddress = "http://schemas.microsoft.com/mapi/proptag/0x39FE001F";
    private const string DeliveryTime = "http://schemas.microsoft.com/mapi/proptag/0x0E060040";

    /// <summary>PR_CONVERSATION_ID (binary); the same value Outlook shows as MailItem.ConversationID.</summary>
    private const string ConversationIdProperty = "http://schemas.microsoft.com/mapi/proptag/0x30130102";

    /// <summary>PR_LAST_MODIFICATION_TIME; by schema name Outlook returns UTC in tables and the property accessor.</summary>
    private const string LastModifiedProperty = "http://schemas.microsoft.com/mapi/proptag/0x30080040";

    private static readonly string[] Colors =
    [
        "none", "red", "orange", "peach", "yellow", "green", "teal", "olive", "blue", "purple", "maroon", "steel", "dark_steel",
        "gray", "dark_gray", "black", "dark_red", "dark_orange", "dark_peach", "dark_yellow", "dark_green", "dark_teal", "dark_olive",
        "dark_blue", "dark_purple", "dark_maroon",
    ];

    public Task<IReadOnlyList<MailAccount>> ListAccountsAsync(CancellationToken cancellationToken) =>
        outlook.RunAsync<IReadOnlyList<MailAccount>>(session =>
        {
            using var scope = new ComScope();
            return OutlookFolders.Accounts(session, scope);
        }, cancellationToken);

    public Task<Page<MailSummary>> ListAsync(MailQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic store = OutlookFolders.Store(session, scope, query.AccountId);
            var accountId = OutlookIds.Account((string)store.StoreID);
            dynamic folder = OutlookFolders.Folder(store, scope, query.Folder);
            var filter = Filter(query);
            dynamic table = scope.Track(filter is null ? folder.GetTable() : folder.GetTable(filter, 0));
            dynamic columns = scope.Track(table.Columns);
            columns.RemoveAll();
            foreach (var column in new[] { "EntryID", "Subject", Received, "SenderName", SenderSmtp, "SenderEmailAddress", "UnRead", "Categories", HasAttachment, ConversationIdProperty, LastModifiedProperty })
            {
                columns.Add(column);
            }

            table.Sort("[ReceivedTime]", query.Sort == MailSort.ReceivedDescending);
            var storeId = (string)store.StoreID;
            var items = new List<MailSummary>();
            var skipped = 0;
            while (!(bool)table.EndOfTable && items.Count <= query.Limit)
            {
                dynamic row = scope.Track(table.GetNextRow());
                object?[] v = row.GetValues();

                // Outlook filters dates to the minute; check the exact bounds here.
                var received = Utc(v[2]);
                if ((query.ReceivedFrom is { } from && !(received >= from)) || (query.ReceivedUntil is { } until && !(received < until)))
                {
                    continue;
                }

                if (skipped++ < query.Offset)
                {
                    continue;
                }

                var senderAddress = v[4] as string is { Length: > 0 } smtp ? smtp : v[5] as string;
                items.Add(new MailSummary(
                    OutlookIds.Item(storeId, (string)v[0]!),
                    accountId,
                    v[1] as string,
                    v[3] is null && senderAddress is null ? null : new MailAddress(v[3] as string, senderAddress),
                    received,
                    v[6] is bool unread && !unread,
                    OutlookFolders.SplitCategories(v[7]),
                    v[8] is bool has && has,
                    ConversationHex(v[9]),
                    Utc(v[10])));
            }

            var more = items.Count > query.Limit;
            return new Page<MailSummary>(more ? items[..query.Limit] : items, more);
        }, cancellationToken);
    }

    public Task<MailMessage> GetAsync(string id, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            if (!OutlookIds.TryParseItem(id, out var storeId, out var entryId, out _))
            {
                throw OutlookException.NotFound("Mail");
            }

            using var scope = new ComScope();
            dynamic item = Item(session, scope, entryId, storeId, "Mail");
            // 43 = mail, 45 = post, 53-57 = meeting requests and responses. Appointments, contacts etc. are not mails.
            var itemClass = (int)item.Class;
            if (itemClass is not (43 or 45 or (>= 53 and <= 57)))
            {
                throw OutlookException.NotFound("Mail");
            }

            var to = new List<MailAddress>();
            var cc = new List<MailAddress>();
            if (itemClass != 45) // posts have no recipients
            {
                dynamic recipients = scope.Track(item.Recipients);
                for (var i = 1; i <= (int)recipients.Count; i++)
                {
                    dynamic r = scope.Track(recipients.Item(i));
                    var address = new MailAddress((string)r.Name, Property(r, SmtpAddress) as string ?? (string)r.Address);
                    ((int)r.Type == 2 ? cc : to).Add(address); // 1 = To, 2 = Cc, 3 = Bcc (shown with To on own drafts)
                }
            }

            var attachments = new List<MailAttachment>();
            dynamic files = scope.Track(item.Attachments);
            for (var i = 1; i <= (int)files.Count; i++)
            {
                dynamic a = scope.Track(files.Item(i));
                attachments.Add(new MailAttachment((string)a.FileName, (int)a.Size));
            }

            var html = (int)item.BodyFormat == 2; // olFormatHTML
            var summary = new MailSummary(
                id,
                OutlookIds.Account(storeId),
                (string)item.Subject,
                new MailAddress((string)item.SenderName, Property(item, SenderSmtp) as string ?? (string)item.SenderEmailAddress),
                Utc(Property(item, DeliveryTime)),
                !(bool)item.UnRead,
                OutlookFolders.SplitCategories((string)item.Categories),
                attachments.Count > 0,
                ConversationHex(Property(item, ConversationIdProperty)),
                Utc(Property(item, LastModifiedProperty)));
            return new MailMessage(
                summary, to, cc, html ? (string)item.HTMLBody : (string)item.Body, html ? BodyFormat.Html : BodyFormat.Text,
                attachments, (string)item.ConversationTopic, ((int)item.Importance) switch { 0 => "low", 2 => "high", _ => "normal" });
        }, cancellationToken);

    public Task SaveAttachmentsAsync(string id, IReadOnlyList<AttachmentTarget> targets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return outlook.RunAsync(session =>
        {
            if (!OutlookIds.TryParseItem(id, out var storeId, out var entryId, out _))
            {
                throw OutlookException.NotFound("Mail");
            }

            using var scope = new ComScope();
            dynamic item = Item(session, scope, entryId, storeId, "Mail");
            dynamic files = scope.Track(item.Attachments);
            var count = (int)files.Count;
            foreach (var target in targets)
            {
                if (target.Index < 0 || target.Index >= count)
                {
                    throw OutlookException.NotFound("Attachment");
                }

                // Core checked the folder and chose a file name that does not exist yet; never overwrite.
                if (File.Exists(target.Path))
                {
                    throw OutlookException.Invalid("The target file exists already; nothing was overwritten.");
                }

                dynamic attachment = scope.Track(files.Item(target.Index + 1));
                attachment.SaveAsFile(target.Path);
            }

            return true; // the mail itself is not saved, so it stays unchanged
        }, cancellationToken);
    }

    /// <summary>Hex form of PR_CONVERSATION_ID, as MailItem.ConversationID shows it; tables may return bytes or a hex string.</summary>
    internal static string? ConversationHex(object? value) => value switch
    {
        byte[] { Length: > 0 } bytes => Convert.ToHexString(bytes),
        string { Length: > 0 } text => text.ToUpperInvariant(),
        _ => null,
    };

    public Task<IReadOnlyList<Category>> ListAsync(string? accountId, string? folder, bool includeCounts, CancellationToken cancellationToken) =>
        outlook.RunAsync<IReadOnlyList<Category>>(session =>
        {
            using var scope = new ComScope();
            dynamic store = OutlookFolders.Store(session, scope, accountId);
            var master = new List<Category>();
            dynamic categories = scope.Track(store.Categories);
            for (var i = 1; i <= (int)categories.Count; i++)
            {
                dynamic c = scope.Track(categories.Item(i));
                var color = (int)c.Color;
                var key = (int)c.ShortcutKey;
                master.Add(new Category((string)c.Name, color >= 0 && color < Colors.Length ? Colors[color] : "none",
                    key is >= 2 and <= 12 ? $"Ctrl+F{key}" : null, true, null));
            }

            // Categorised mails of the folder only, one column, through a table (not reading the folder).
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            dynamic target = OutlookFolders.Folder(store, scope, folder ?? "inbox");
            dynamic table = scope.Track(target.GetTable($"@SQL=NOT (\"{Keywords}\" IS NULL)", 0));
            dynamic columns = scope.Track(table.Columns);
            columns.RemoveAll();
            columns.Add("Categories");
            while (!(bool)table.EndOfTable)
            {
                dynamic row = scope.Track(table.GetNextRow());
                object?[] v = row.GetValues();
                foreach (var name in OutlookFolders.SplitCategories(v[0]))
                {
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                }
            }

            var result = master.Select(c => c with { InboxCount = includeCounts ? counts.GetValueOrDefault(c.Name) : null }).ToList();
            result.AddRange(counts.Keys
                .Where(n => !master.Any(c => string.Equals(c.Name, n, StringComparison.OrdinalIgnoreCase)))
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .Select(n => new Category(n, "none", null, false, includeCounts ? counts[n] : null)));
            return result;
        }, cancellationToken);

    internal static dynamic Item(dynamic session, ComScope scope, string entryId, string storeId, string what)
    {
        try
        {
            return scope.Track(session.GetItemFromID(entryId, storeId));
        }
        catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex) && !OutlookConnection.IsBusy(ex))
        {
            throw OutlookException.NotFound(what);
        }
    }

    internal static object? Property(dynamic item, string schema)
    {
        try
        {
            dynamic accessor = item.PropertyAccessor;
            try
            {
                return accessor.GetProperty(schema);
            }
            finally
            {
                Marshal.ReleaseComObject(accessor);
            }
        }
        catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex))
        {
            return null; // property not set on this item
        }
    }

    /// <summary>COM returns UTC for DASL columns and PropertyAccessor; "no date" is 4501-01-01.</summary>
    internal static DateTimeOffset? Utc(object? value) =>
        value is DateTime d && d.Year < 4000 ? new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc)) : null;

    private static string? Filter(MailQuery q)
    {
        var parts = new List<string>();
        if (q.Category is not null)
        {
            parts.Add($"\"{Keywords}\" = {OutlookFolders.Quote(q.Category)}");
        }

        if (q.UnreadOnly)
        {
            parts.Add("\"urn:schemas:httpmail:read\" = 0");
        }

        // Minute precision in Outlook: widen to whole minutes, the exact check happens while reading.
        if (q.ReceivedFrom is { } from)
        {
            parts.Add($"\"{Received}\" >= '{Dasl(Floor(from))}'");
        }

        if (q.ReceivedUntil is { } until)
        {
            parts.Add($"\"{Received}\" < '{Dasl(Floor(until).AddMinutes(1))}'");
        }

        if (q.SubjectContains is not null)
        {
            parts.Add($"\"urn:schemas:httpmail:subject\" LIKE {OutlookFolders.Quote("%" + q.SubjectContains + "%")}");
        }

        if (q.FromContains is not null)
        {
            var like = OutlookFolders.Quote("%" + q.FromContains + "%");
            parts.Add($"(\"urn:schemas:httpmail:fromname\" LIKE {like} OR \"urn:schemas:httpmail:fromemail\" LIKE {like})");
        }

        return parts.Count == 0 ? null : "@SQL=" + string.Join(" AND ", parts);
    }

    private static DateTimeOffset Floor(DateTimeOffset value) => value.AddTicks(-(value.UtcTicks % TimeSpan.TicksPerMinute));

    /// <summary>DASL compares dates in UTC.</summary>
    private static string Dasl(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
