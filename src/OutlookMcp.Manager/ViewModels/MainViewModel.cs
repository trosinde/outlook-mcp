using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using OutlookMcp.Core.Ipc;
using OutlookMcp.Manager.Services;

namespace OutlookMcp.Manager.ViewModels;

/// <summary>Window shell. The pages from the UI proposal follow in milestone 4.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ConnectedClients _clients;

    [ObservableProperty]
    private string _selectedPage = "Nav.Overview";

    public MainViewModel(ConnectedClients clients, IUiDispatcher dispatcher)
    {
        _clients = clients;
        Refresh();
        _clients.Changed += (_, _) => dispatcher.Post(Refresh);
    }

    /// <summary>Navigation entries (resource keys), order as in the UI proposal.</summary>
    public IReadOnlyList<string> Pages { get; } =
        ["Nav.Overview", "Nav.Accounts", "Nav.Clients", "Nav.Tools", "Nav.Audit", "Nav.Settings"];

    public ObservableCollection<ConnectedClient> Clients { get; } = [];

    public bool IsOverview => SelectedPage == "Nav.Overview";

    partial void OnSelectedPageChanged(string value) => OnPropertyChanged(nameof(IsOverview));

    private void Refresh()
    {
        Clients.Clear();
        foreach (var client in _clients.Current)
        {
            Clients.Add(client);
        }
    }
}
