using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Text;
using static OutlookMcp.Core.Tools.WriteHelpers;

namespace OutlookMcp.Core.Tools;

/// <summary>Changing, sending and deleting mail tools (spec section 4). Rights and approval come from the gate.</summary>
internal sealed class MailWriteTools(ToolEnvironment env)
{
    [McpServerTool(Name = "outlook_mail_create_draft", Title = "Create a draft", Destructive = false, OpenWorld = false)]
    [Description("Creates a draft; nothing is sent. Body as Markdown. With reply_to_id the draft answers that mail: " +
                 "recipients, 'AW:' subject and history come from the original, the body goes above the history.")]
    [RequiresCapability(AdapterCapabilities.WriteMail)]
    public Task<CallToolResult> CreateDraftAsync(
        [Description("Account id, address or name. Default: default account. Ignored with reply_to_id.")] string? account = null,
        [Description("Recipients.")] string[]? to = null,
        [Description("Copy recipients.")] string[]? cc = null,
        [Description("Blind copy recipients.")] string[]? bcc = null,
        [Description("Subject. Ignored with reply_to_id.")] string? subject = null,
        [Description("Body as Markdown.")] string? body = null,
        [Description("Mail id to answer (from outlook_mail_list).")] string? reply_to_id = null,
        [Description("With reply_to_id: answer all recipients. Default false.")] bool reply_all = false,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        string? accountId = null;
        if (!string.IsNullOrWhiteSpace(reply_to_id))
        {
            var original = await env.Adapter.Mail.GetAsync(reply_to_id.Trim(), cancellationToken).ConfigureAwait(false);
            await env.EnsureVisibleAsync(original.Summary.AccountId, calendar: false, cancellationToken).ConfigureAwait(false);
            accountId = original.Summary.AccountId;
        }
        else
        {
            accountId = (await env.ResolveAccountAsync(account, calendar: false, cancellationToken).ConfigureAwait(false)).Id;
        }

        var id = await env.Adapter.MailWriter.CreateDraftAsync(new MailDraft
        {
            AccountId = accountId,
            To = Addresses(to, nameof(to)),
            Cc = Addresses(cc, nameof(cc)),
            Bcc = Addresses(bcc, nameof(bcc)),
            Subject = subject,
            BodyHtml = MarkdownToHtml.Convert(body),
            ReplyToId = string.IsNullOrWhiteSpace(reply_to_id) ? null : reply_to_id.Trim(),
            ReplyAll = reply_all,
        }, cancellationToken).ConfigureAwait(false);
        return new { Id = id, Saved = "drafts", ReplyToId = reply_to_id };
    });

    [McpServerTool(Name = "outlook_mail_set_category", Title = "Set mail categories", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Adds and/or removes categories on a mail. Outlook shows the change immediately.")]
    [RequiresCapability(AdapterCapabilities.WriteMail)]
    public Task<CallToolResult> SetCategoryAsync(
        [Description("Mail id.")] string id,
        [Description("Categories to add.")] string[]? add = null,
        [Description("Categories to remove.")] string[]? remove = null,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var mailId = await VisibleMailAsync(id, cancellationToken).ConfigureAwait(false);
        var (plus, minus) = (Names(add), Names(remove));
        if (plus.Count + minus.Count == 0)
        {
            throw OutlookException.Invalid("Give at least one category in add or remove.");
        }

        var categories = await env.Adapter.MailWriter.SetCategoriesAsync(mailId, plus, minus, cancellationToken).ConfigureAwait(false);
        return new { Id = mailId, Categories = categories };
    });

    [McpServerTool(Name = "outlook_mail_set_followup", Title = "Flag a mail", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Flags a mail for follow-up: due today, tomorrow, this_week, next_week, no_date or a date (2026-11-20).")]
    [RequiresCapability(AdapterCapabilities.WriteMail)]
    public Task<CallToolResult> SetFollowUpAsync(
        [Description("Mail id.")] string id,
        [Description("today, tomorrow, this_week, next_week, no_date (default) or yyyy-MM-dd.")] string due = "no_date",
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var mailId = await VisibleMailAsync(id, cancellationToken).ConfigureAwait(false);
        var flag = ParseFollowUp(due);
        await env.Adapter.MailWriter.SetFollowUpAsync(mailId, flag, cancellationToken).ConfigureAwait(false);
        return new { Id = mailId, FollowUp = flag.Kind, Due = flag.Due };
    });

    [McpServerTool(Name = "outlook_mail_clear_followup", Title = "Remove a flag", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Removes the follow-up flag of a mail.")]
    [RequiresCapability(AdapterCapabilities.WriteMail)]
    public Task<CallToolResult> ClearFollowUpAsync([Description("Mail id.")] string id, CancellationToken cancellationToken = default) =>
        ToolResults.RunAsync(async () =>
        {
            var mailId = await VisibleMailAsync(id, cancellationToken).ConfigureAwait(false);
            await env.Adapter.MailWriter.ClearFollowUpAsync(mailId, cancellationToken).ConfigureAwait(false);
            return new { Id = mailId, FollowUp = "none" };
        });

    [McpServerTool(Name = "outlook_mail_send", Title = "Send a mail", Destructive = true, OpenWorld = true)]
    [Description("Sends a new mail from one of your own Exchange accounts. Needs your approval by default. Body as Markdown.")]
    [RequiresCapability(AdapterCapabilities.SendMail)]
    public Task<CallToolResult> SendAsync(
        [Description("Recipients (at least one).")] string[] to,
        [Description("Subject.")] string subject,
        [Description("Body as Markdown.")] string body,
        [Description("Copy recipients.")] string[]? cc = null,
        [Description("Blind copy recipients.")] string[]? bcc = null,
        [Description("Sending account: id, address or name. Default: default account.")] string? account = null,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var sender = await env.ResolveAccountAsync(account, calendar: false, cancellationToken).ConfigureAwait(false);
        if (sender.Kind != AccountKind.Exchange)
        {
            throw OutlookException.Invalid($"'{sender.DisplayName}' cannot send: only own Exchange accounts can.");
        }

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw OutlookException.Invalid("subject is required.");
        }

        var sent = await env.Adapter.MailWriter.SendAsync(new MailDraft
        {
            AccountId = sender.Id,
            To = Addresses(to, nameof(to), required: true),
            Cc = Addresses(cc, nameof(cc)),
            Bcc = Addresses(bcc, nameof(bcc)),
            Subject = subject.Trim(),
            BodyHtml = MarkdownToHtml.Convert(body),
        }, cancellationToken).ConfigureAwait(false);
        return new { Sent = true, From = sent.From ?? sender.EmailAddress };
    });

    [McpServerTool(Name = "outlook_mail_reply", Title = "Send a reply", Destructive = true, OpenWorld = true)]
    [Description("Sends a reply to a mail. Needs your approval by default. To only prepare a reply, use outlook_mail_create_draft with reply_to_id.")]
    [RequiresCapability(AdapterCapabilities.SendMail)]
    public Task<CallToolResult> ReplyAsync(
        [Description("Mail id to answer.")] string id,
        [Description("Reply text as Markdown; it goes above the history.")] string body,
        [Description("Answer all recipients. Default false.")] bool reply_all = false,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        var mailId = await VisibleMailAsync(id, cancellationToken).ConfigureAwait(false);
        var sent = await env.Adapter.MailWriter.ReplyAsync(mailId, MarkdownToHtml.Convert(body), reply_all, cancellationToken).ConfigureAwait(false);
        return new { Sent = true, ReplyTo = mailId, From = sent.From };
    });

    [McpServerTool(Name = "outlook_mail_delete", Title = "Delete a mail", Destructive = true, OpenWorld = false)]
    [Description("Moves a mail to Deleted Items. Needs your approval by default.")]
    [RequiresCapability(AdapterCapabilities.WriteMail)]
    public Task<CallToolResult> DeleteAsync([Description("Mail id.")] string id, CancellationToken cancellationToken = default) =>
        ToolResults.RunAsync(async () =>
        {
            var mailId = await VisibleMailAsync(id, cancellationToken).ConfigureAwait(false);
            await env.Adapter.MailWriter.DeleteAsync(mailId, cancellationToken).ConfigureAwait(false);
            return new { Deleted = true, Id = mailId, MovedTo = "deleted" };
        });

    private async Task<string> VisibleMailAsync(string id, CancellationToken cancellationToken)
    {
        var mailId = RequireId(id);
        var mail = await env.Adapter.Mail.GetAsync(mailId, cancellationToken).ConfigureAwait(false);
        await env.EnsureVisibleAsync(mail.Summary.AccountId, calendar: false, cancellationToken).ConfigureAwait(false);
        return mailId;
    }
}
