using System.ComponentModel;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Attachments;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

/// <summary>
/// outlook_mail_save_attachments (change mail-conversation-attachments): saves attachments into an allowed folder and
/// returns their text. Changes nothing on the mail; rights and approval come from the gate.
/// </summary>
internal sealed class MailAttachmentTools(ToolEnvironment env)
{
    public const long MaxAttachmentBytes = 25L * 1024 * 1024;
    public const int DefaultMaxChars = 20_000;
    public const int MaxMaxChars = 200_000;

    [McpServerTool(Name = ToolInfos.SaveAttachments, Title = "Save mail attachments", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Saves the attachments of one mail into a local folder the owner allowed (Settings → Allowed attachment folders) " +
                 "and returns the text of txt, md, csv, docx, xlsx, pptx and pdf files. Existing files are never overwritten; " +
                 "the mail is not changed. Attachments over 25 MB are skipped.")]
    [RequiresCapability(AdapterCapabilities.ReadMail)]
    public Task<CallToolResult> SaveAsync(
        [Description("Mail id from outlook_mail_list.")] string id,
        [Description("Absolute local folder inside an allowed attachment folder. Created if missing.")] string target_folder,
        [Description("Only these attachment names. Default: all attachments.")] string[]? names = null,
        [Description("Return the text of supported files. Default true.")] bool extract_text = true,
        [Description("Maximum text length per file in characters. Default 20000.")] int max_chars = DefaultMaxChars,
        CancellationToken cancellationToken = default) => ToolResults.RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw OutlookException.Invalid("id is required.");
        }

        if (max_chars < 1 || max_chars > MaxMaxChars)
        {
            throw OutlookException.Invalid($"max_chars must be between 1 and {MaxMaxChars}.");
        }

        // The path check comes first: a refused target writes nothing and reads no mail.
        var folder = AttachmentTargetPolicy.ResolveFolder(target_folder, env.AllowedAttachmentFolders);

        var mail = await env.Adapter.Mail.GetAsync(id.Trim(), cancellationToken).ConfigureAwait(false);
        await env.EnsureVisibleAsync(mail.Summary.AccountId, calendar: false, cancellationToken).ConfigureAwait(false);

        var wanted = names is { Length: > 0 } ? new HashSet<string>(names.Where(n => !string.IsNullOrWhiteSpace(n)), StringComparer.OrdinalIgnoreCase) : null;
        // One slot per answer line, in the order of the mail's attachments; names that are not attached come last.
        var results = new List<SavedAttachmentOut?>();
        var targets = new List<(AttachmentTarget Target, MailAttachment Attachment, int Slot)>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folderCreated = false;
        for (var i = 0; i < mail.Attachments.Count; i++)
        {
            var attachment = mail.Attachments[i];
            if (wanted is not null && !wanted.Contains(attachment.Name))
            {
                continue;
            }

            if (attachment.Size > MaxAttachmentBytes)
            {
                results.Add(new SavedAttachmentOut(attachment.Name, null, attachment.Size, null, false, "too_large"));
                continue;
            }

            if (!folderCreated)
            {
                Directory.CreateDirectory(folder);
                folderCreated = true;
            }

            var path = AttachmentTargetPolicy.UniquePath(folder, AttachmentTargetPolicy.SafeFileName(attachment.Name), taken);
            targets.Add((new AttachmentTarget(i, path), attachment, results.Count));
            results.Add(null);
        }

        if (wanted is not null)
        {
            foreach (var missing in wanted.Where(n => !mail.Attachments.Any(a => string.Equals(a.Name, n, StringComparison.OrdinalIgnoreCase))))
            {
                results.Add(new SavedAttachmentOut(missing, null, 0, null, false, "not_found"));
            }
        }

        if (targets.Count > 0)
        {
            await env.Adapter.Mail.SaveAttachmentsAsync(mail.Summary.Id, [.. targets.Select(t => t.Target)], cancellationToken).ConfigureAwait(false);
        }

        foreach (var (target, attachment, slot) in targets)
        {
            var file = new FileInfo(target.Path);
            var size = file.Exists ? file.Length : attachment.Size;
            if (!extract_text || !AttachmentTextExtractor.IsSupported(target.Path))
            {
                results[slot] = new SavedAttachmentOut(attachment.Name, target.Path, size, null, false, null);
                continue;
            }

            var text = await env.TextExtractor.ExtractAsync(target.Path, max_chars, cancellationToken).ConfigureAwait(false);
            results[slot] = new SavedAttachmentOut(attachment.Name, target.Path, size, text.Text, text.Truncated, text.Failed ? "text_failed" : null);
        }

        return new SaveAttachmentsOut(mail.Summary.Id, folder, [.. results.OfType<SavedAttachmentOut>()]);
    });
}

internal sealed record SavedAttachmentOut(
    string Name,
    string? Path,
    long Size,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Text,
    bool TextTruncated,
    string? SkippedReason);

internal sealed record SaveAttachmentsOut(string Id, string TargetFolder, IReadOnlyList<SavedAttachmentOut> Attachments);
