using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Text;

namespace OutlookMcp.Core.Tools;

/// <summary>Reading mail tools (spec section 4). Parameter names are snake_case because clients see them.</summary>
internal sealed class MailReadTools(ToolEnvironment env)
{
    [McpServerTool(Name = "outlook_mail_list_accounts", Title = "List accounts", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the mail accounts the AI may see, with the default account. Use an account's id, address or name in other tools.")]
    [RequiresCapability(AdapterCapabilities.ReadMail)]
    public Task<CallToolResult> ListAccountsAsync(CancellationToken cancellationToken) => ToolResults.RunAsync(async () =>
    {
        var accounts = await env.Adapter.Mail.ListAccountsAsync(cancellationToken).ConfigureAwait(false);
        return accounts
            .Where(env.Visibility.IsMailVisible)
            .Select(a => new AccountOut(a.Id, a.DisplayName, a.EmailAddress, a.Kind, a.IsDefault))
            .ToList();
    });

    [McpServerTool(Name = "outlook_mail_list", Title = "List mails", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists mails of a folder, newest first. Filter by category (exact name, case-insensitive), unread, date, subject or sender. " +
                 "For 'the newest 5 mails of a category': category=<name>, folder=inbox, limit=5.")]
    [RequiresCapability(AdapterCapabilities.ReadMail)]
    public Task<CallToolResult> ListAsync(
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        [Description("inbox, sent, drafts, deleted, junk, outbox, or a path like 'Inbox/Projects'.")] string folder = "inbox",
        [Description("Only mails with this category.")] string? category = null,
        [Description("Only unread mails.")] bool unread_only = false,
        [Description("Received at or after, ISO 8601. Without offset: local time.")] string? since = null,
        [Description("Received before, ISO 8601. Without offset: local time.")] string? until = null,
        [Description("Subject contains this text.")] string? subject_contains = null,
        [Description("Sender name or address contains this text.")] string? from = null,
        [Description("received_desc (default) or received_asc.")] string sort = "received_desc",
        [Description("Maximum number of mails, 1 to 500. Default 50.")] int limit = Limits.Default,
        [Description("Number of mails to skip, for paging.")] int offset = 0,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var target = await env.ResolveAccountAsync(account, calendar: false, cancellationToken).ConfigureAwait(false);
        var query = new MailQuery
        {
            AccountId = target.Id,
            Folder = string.IsNullOrWhiteSpace(folder) ? "inbox" : folder.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            UnreadOnly = unread_only,
            ReceivedFrom = DateInput.ParseOptional(since, env.Zone, nameof(since)),
            ReceivedUntil = DateInput.ParseOptional(until, env.Zone, nameof(until)),
            SubjectContains = string.IsNullOrWhiteSpace(subject_contains) ? null : subject_contains,
            FromContains = string.IsNullOrWhiteSpace(from) ? null : from,
            Sort = sort?.Trim().ToLowerInvariant() switch
            {
                null or "" or "received_desc" => MailSort.ReceivedDescending,
                "received_asc" => MailSort.ReceivedAscending,
                _ => throw OutlookException.Invalid("sort must be received_desc or received_asc."),
            },
            Limit = Limits.Normalize(limit),
            Offset = Limits.NormalizeOffset(offset),
        };

        var page = await env.Adapter.Mail.ListAsync(query, cancellationToken).ConfigureAwait(false);
        var items = page.Items.Select(m => new MailSummaryOut(
            m.Id, m.Subject, AddressOut.From(m.From), m.Received is { } r ? env.Local(r) : null, m.IsRead, m.Categories, m.HasAttachments,
            m.ConversationId, m.LastModified is { } changed ? env.Local(changed) : null)).ToList();
        return new MailListOut(target.DisplayName, query.Folder, items, page.HasMore, TimeZones.Name(env.Zone));
    });

    [McpServerTool(Name = "outlook_mail_get", Title = "Read a mail", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads one mail by id (from outlook_mail_list). The body is returned as Markdown.")]
    [RequiresCapability(AdapterCapabilities.ReadMail)]
    public Task<CallToolResult> GetAsync(
        [Description("Mail id from outlook_mail_list.")] string id,
        [Description("Include the body. Default true.")] bool include_body = true,
        [Description("Maximum body length in characters. Default 20000.")] int max_body_chars = BodyText.DefaultMaxChars,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw OutlookException.Invalid("id is required.");
        }

        var mail = await env.Adapter.Mail.GetAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        await env.EnsureVisibleAsync(mail.Summary.AccountId, calendar: false, cancellationToken).ConfigureAwait(false);

        string? body = null;
        var truncated = false;
        if (include_body)
        {
            (body, truncated) = BodyText.Limit(BodyText.ToMarkdown(mail.Body, mail.BodyFormat), max_body_chars);
        }

        var s = mail.Summary;
        return new MailOut(
            s.Id, s.Subject, AddressOut.From(s.From),
            [.. mail.To.Select(AddressOut.From)], [.. mail.Cc.Select(AddressOut.From)],
            s.Received is { } r ? env.Local(r) : null, s.IsRead, s.Categories, mail.Importance, mail.ConversationTopic,
            mail.Attachments, body, truncated, TimeZones.Name(env.Zone),
            s.ConversationId, s.LastModified is { } changed ? env.Local(changed) : null);
    });

    [McpServerTool(Name = "outlook_mail_list_categories", Title = "List categories", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the categories of an account's master list with color and shortcut, plus categories found only on mails " +
                 "(in_master_list=false). With include_counts=true also the number of mails per category in the folder.")]
    [RequiresCapability(AdapterCapabilities.ReadCategories)]
    public Task<CallToolResult> ListCategoriesAsync(
        [Description("Account id, address or name. Default: default account.")] string? account = null,
        [Description("Count mails per category. Default false.")] bool include_counts = false,
        [Description("Folder searched for counts and for categories outside the master list. Default inbox.")] string folder = "inbox",
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var target = await env.ResolveAccountAsync(account, calendar: false, cancellationToken).ConfigureAwait(false);
        var folderName = string.IsNullOrWhiteSpace(folder) ? "inbox" : folder.Trim();
        var categories = await env.Adapter.Categories.ListAsync(target.Id, folderName, include_counts, cancellationToken).ConfigureAwait(false);
        return new CategoryListOut(
            target.DisplayName,
            folderName,
            [.. categories.Select(c => new CategoryOut(c.Name, c.Color, c.ShortcutKey, c.InMasterList, include_counts ? c.InboxCount ?? 0 : null))]);
    });
}

/// <summary>The adapter capability a tool needs; tools without it are not offered (spec section 3).</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RequiresCapabilityAttribute(AdapterCapabilities capability) : Attribute
{
    public AdapterCapabilities Capability { get; } = capability;
}
