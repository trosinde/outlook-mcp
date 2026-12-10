using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Configuration;

/// <summary>Visibility switches from settings.json; accounts without a switch follow the spec default.</summary>
public sealed class SettingsAccountVisibility(Func<AppSettings> settings) : AccountVisibility
{
    public override bool IsMailVisible(MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return settings().Accounts.TryGetValue(account.Id, out var own) && own.Mail is { } mail ? mail : base.IsMailVisible(account);
    }

    public override bool IsCalendarVisible(MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return settings().Accounts.TryGetValue(account.Id, out var own) && own.Calendar is { } calendar ? calendar : base.IsCalendarVisible(account);
    }

    public override string? DefaultAccountId => settings().DefaultAccount;
}
