using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Pages;

/// <summary>One mailbox with its two visibility switches (artboard 2).</summary>
internal sealed partial class AccountRow : ObservableObject
{
    public AccountRow(MailAccount account, bool mail, bool calendar)
    {
        Account = account;
        MailVisible = mail;
        CalendarVisible = calendar;
    }

    public MailAccount Account { get; }

    public string Name => Account.DisplayName;

    public string Address => Account.EmailAddress ?? string.Empty;

    public string Kind => Strings.Text("AccountKind_" + Account.Kind);

    public bool CanSend => Account.Kind == AccountKind.Exchange;

    [ObservableProperty]
    public partial bool MailVisible { get; set; }

    [ObservableProperty]
    public partial bool CalendarVisible { get; set; }
}

/// <summary>Choice in "Default sender"; Id null = Outlook's default account.</summary>
internal sealed record SenderChoice(string? Id, string Label);

/// <summary>Page Accounts (artboard 2): visibility per mailbox for mail and calendar, default sender, connection test.</summary>
internal sealed partial class AccountsViewModel(SettingsStore settings, IAdapterSource adapters, OutlookHealthMonitor health) : ObservableObject, IPage
{
    public ObservableCollection<AccountRow> Accounts { get; } = [];

    public ObservableCollection<SenderChoice> Senders { get; } = [];

    [ObservableProperty]
    public partial SenderChoice? DefaultSender { get; set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial TrayPill? ConnectionPill { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsLoaded { get; private set; }

    public void OnShown() => _ = LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        Accounts.Clear();
        Senders.Clear();
        IsLoaded = false;
        if (adapters.Adapter is not { } adapter || health.State != AdapterState.Ready)
        {
            Message = Strings.Text("AccountsNeedOutlookFormat", Strings.Health(health.State));
            return;
        }

        try
        {
            var visibility = new SettingsAccountVisibility(() => settings.Current);
            var accounts = await adapter.Mail.ListAccountsAsync(CancellationToken.None).ConfigureAwait(true);
            Senders.Add(new SenderChoice(null, Strings.Text("AccountsOutlookDefault")));
            foreach (var account in accounts)
            {
                Accounts.Add(new AccountRow(account, visibility.IsMailVisible(account), visibility.IsCalendarVisible(account)));
                if (account.Kind == AccountKind.Exchange)
                {
                    Senders.Add(new SenderChoice(account.Id, account.EmailAddress is { } a ? $"{account.DisplayName} <{a}>" : account.DisplayName));
                }
            }

            DefaultSender = Senders.FirstOrDefault(s => s.Id == settings.Current.DefaultAccount) ?? Senders[0];
            Message = string.Empty;
            IsLoaded = true;
        }
        catch (OutlookException ex)
        {
            Message = ex.Message;
        }
    }

    /// <summary>Stores a switch only where it differs from the spec default, so new defaults still apply to the rest.</summary>
    [RelayCommand(CanExecute = nameof(IsLoaded))]
    private void Save()
    {
        var defaults = new AccountVisibility();
        try
        {
            settings.Update(s =>
            {
                foreach (var row in Accounts)
                {
                    var mail = row.MailVisible == defaults.IsMailVisible(row.Account) ? (bool?)null : row.MailVisible;
                    var calendar = row.CalendarVisible == defaults.IsCalendarVisible(row.Account) ? (bool?)null : row.CalendarVisible;
                    if (mail is null && calendar is null)
                    {
                        s.Accounts.Remove(row.Account.Id);
                    }
                    else
                    {
                        var own = s.Accounts.TryGetValue(row.Account.Id, out var existing) ? existing : new AccountSettings();
                        own.Mail = mail;
                        own.Calendar = calendar;
                        s.Accounts[row.Account.Id] = own;
                    }
                }

                s.DefaultAccount = DefaultSender?.Id;
            });
            Message = Strings.Text("SavedMessage");
        }
        catch (IOException ex)
        {
            Message = ex.Message;
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (adapters.Adapter is not { } adapter)
        {
            ConnectionPill = new TrayPill(Strings.HealthShort(AdapterState.Unreachable), TrayTone.Error);
            return;
        }

        ConnectionPill = new TrayPill(Strings.HealthShort(null), TrayTone.Neutral);
        var status = await adapter.GetStatusAsync(CancellationToken.None).ConfigureAwait(true);
        ConnectionPill = new TrayPill(
            status.State == AdapterState.Ready ? Strings.Text("AccountsConnectionOk") : Strings.Health(status.State),
            status.State == AdapterState.Ready ? TrayTone.Ok : TrayTone.Error);
    }
}
