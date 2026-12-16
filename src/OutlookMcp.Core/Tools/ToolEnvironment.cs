using OutlookMcp.Core.Attachments;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

/// <summary>What every tool needs: the active adapter, the local time zone and the visibility rules.</summary>
/// <param name="allowedAttachmentFolders">Current «Allowed attachment folders»; read on every call, so changes need no restart.</param>
public sealed class ToolEnvironment(
    IOutlookAdapter adapter,
    TimeZoneInfo zone,
    TimeProvider time,
    AccountVisibility visibility,
    Func<IReadOnlyList<string>>? allowedAttachmentFolders = null,
    IAttachmentTextExtractor? textExtractor = null)
{
    public IOutlookAdapter Adapter { get; } = adapter;

    public TimeZoneInfo Zone { get; } = zone;

    public TimeProvider Time { get; } = time;

    public AccountVisibility Visibility { get; } = visibility;

    public IReadOnlyList<string> AllowedAttachmentFolders => allowedAttachmentFolders?.Invoke() ?? [];

    public IAttachmentTextExtractor TextExtractor { get; } = textExtractor ?? new AttachmentTextExtractor();

    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(Time.GetUtcNow(), Zone);

    public DateTimeOffset Local(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);

    /// <summary>Resolves an account by id, address or name; null = the chosen default account, else Outlook's default. Hidden accounts are not found.</summary>
    public async Task<MailAccount> ResolveAccountAsync(string? account, bool calendar, CancellationToken cancellationToken)
    {
        var accounts = (await Adapter.Mail.ListAccountsAsync(cancellationToken).ConfigureAwait(false))
            .Where(a => calendar ? Visibility.IsCalendarVisible(a) : Visibility.IsMailVisible(a))
            .ToList();

        if (string.IsNullOrWhiteSpace(account))
        {
            return accounts.FirstOrDefault(a => a.Id == Visibility.DefaultAccountId)
                ?? accounts.FirstOrDefault(a => a.IsDefault) ?? accounts.FirstOrDefault()
                ?? throw OutlookException.NotFound("Visible account");
        }

        var key = account.Trim();
        return accounts.FirstOrDefault(a => a.Id == key)
            ?? accounts.FirstOrDefault(a => string.Equals(a.EmailAddress, key, StringComparison.OrdinalIgnoreCase))
            ?? accounts.FirstOrDefault(a => string.Equals(a.DisplayName, key, StringComparison.OrdinalIgnoreCase))
            ?? throw OutlookException.NotFound($"Account '{key}'");
    }

    public async Task EnsureVisibleAsync(string accountId, bool calendar, CancellationToken cancellationToken)
    {
        var accounts = await Adapter.Mail.ListAccountsAsync(cancellationToken).ConfigureAwait(false);
        var owner = accounts.FirstOrDefault(a => a.Id == accountId);
        var visible = owner is not null && (calendar ? Visibility.IsCalendarVisible(owner) : Visibility.IsMailVisible(owner));
        if (!visible)
        {
            throw OutlookException.NotFound(calendar ? "Appointment" : "Mail");
        }
    }
}
