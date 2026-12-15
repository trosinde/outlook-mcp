using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Pages;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Vacation;

namespace OutlookMcp.Manager.Shell;

internal sealed record NavItem(PageKey Key, string Title, string Glyph);

/// <summary>Navigation, footer and the pages of the main window (artboards 1–6 and 11).</summary>
internal sealed partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<PageKey, object> _pages;
    private readonly ManagerEnvironment _environment;

    public MainViewModel(
        OverviewViewModel overview,
        AccountsViewModel accounts,
        ClientsViewModel clients,
        PermissionsViewModel permissions,
        LogViewModel log,
        VacationDeclineViewModel vacation,
        SettingsViewModel settings,
        UpdateService updates,
        ManagerEnvironment environment,
        Platform.UiDispatcher ui)
    {
        Log = log;
        Updates = updates;
        _environment = environment;
        _pages = new()
        {
            [PageKey.Overview] = overview,
            [PageKey.Accounts] = accounts,
            [PageKey.Clients] = clients,
            [PageKey.Permissions] = permissions,
            [PageKey.Log] = log,
            [PageKey.Vacation] = vacation,
            [PageKey.Settings] = settings,
        };
        NavItems =
        [
            new(PageKey.Overview, Strings.Text("NavOverview"), ""),
            new(PageKey.Accounts, Strings.Text("NavAccounts"), ""),
            new(PageKey.Clients, Strings.Text("NavClients"), ""),
            new(PageKey.Permissions, Strings.Text("NavPermissions"), ""),
            new(PageKey.Log, Strings.Text("NavLog"), ""),
            new(PageKey.Vacation, Strings.Text("NavVacation"), ""),
            new(PageKey.Settings, Strings.Text("NavSettings"), ""),
        ];
        Current = NavItems[0];
        Page = overview;
        updates.PropertyChanged += (_, _) => ui.Post(() =>
        {
            OnPropertyChanged(nameof(FooterVersion));
            InstallUpdateCommand.NotifyCanExecuteChanged();
        });
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public LogViewModel Log { get; }

    public UpdateService Updates { get; }

    [ObservableProperty]
    public partial NavItem Current { get; set; }

    [ObservableProperty]
    public partial object Page { get; private set; }

    public string FooterInstall => Strings.Text(Updates.IsInstalled ? "FooterInstalled" : "FooterPortable");

    public string FooterVersion => $"v{McpSession.ServerVersion} · {Updates.StatusText}";

    public string ProgramFolder => _environment.Directory;

    public void Navigate(PageKey key) => Current = NavItems.First(n => n.Key == key);

    partial void OnCurrentChanged(NavItem value)
    {
        if (value is null)
        {
            return;
        }

        Page = _pages[value.Key];
        if (Page is IPage page)
        {
            page.OnShown();
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private Task InstallUpdateAsync() => Updates.ConfirmAndApplyAsync();

    private bool CanInstallUpdate() => Updates.CanApply;
}
