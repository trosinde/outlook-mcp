namespace OutlookMcp.Core.Stores;

/// <summary>
/// Which accounts the AI may see (spec section 5). Milestone 2 uses the spec default:
/// shared mailboxes of other people are hidden. The switches per account follow with settings (milestone 3).
/// </summary>
public class AccountVisibility
{
    public virtual bool IsMailVisible(MailAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return account.Kind != AccountKind.Shared;
    }

    public virtual bool IsCalendarVisible(MailAccount account) => IsMailVisible(account);

    /// <summary>Account the user chose as default sender; null = Outlook's default account.</summary>
    public virtual string? DefaultAccountId => null;
}
