using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Clients;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Stores;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Shell;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Pages;

/// <summary>A hint on the overview with an optional action (artboard 10).</summary>
internal sealed record OverviewHint(string Text, TrayTone Tone, string? ActionText = null, IRelayCommand? Action = null)
{
    public bool HasAction => Action is not null;
}

/// <summary>One client in the list "Clients": active, set up or not set up.</summary>
internal sealed record OverviewClient(ClientKind Kind, string Name, string Detail, TrayPill Status);

/// <summary>Page Overview (artboard 1 and 10): status, key figures, clients seen today and hints.</summary>
internal sealed partial class OverviewViewModel : ObservableObject, IPage
{
    private readonly OutlookHealthMonitor _health;
    private readonly PipeServer _server;
    private readonly McpSession _session;
    private readonly ApprovalService _approvals;
    private readonly SettingsStore _settings;
    private readonly SqliteAuditLog _audit;
    private readonly IAdapterSource _adapters;
    private readonly ClientSetupService _clients;
    private readonly UiDispatcher _ui;
    private readonly TimeProvider _time;
    private readonly Lazy<IWindowService> _window;

    public OverviewViewModel(
        OutlookHealthMonitor health,
        PipeServer server,
        McpSession session,
        ApprovalService approvals,
        SettingsStore settings,
        SqliteAuditLog audit,
        IAdapterSource adapters,
        ClientSetupService clients,
        UiDispatcher ui,
        TimeProvider time,
        IServiceProvider services)
    {
        _health = health;
        _server = server;
        _session = session;
        _approvals = approvals;
        _settings = settings;
        _audit = audit;
        _adapters = adapters;
        _clients = clients;
        _ui = ui;
        _time = time;
        // The window service needs the main view model, which needs this page: resolve it when first used.
        _window = new Lazy<IWindowService>(() => (IWindowService)services.GetService(typeof(IWindowService))!);
        health.Changed += (_, _) => _ui.Post(RefreshLive);
        server.SessionsChanged += (_, _) => _ui.Post(RefreshLive);
        session.ClientsChanged += (_, _) => _ui.Post(RefreshLive);
        approvals.PendingChanged += (_, _) => _ui.Post(RefreshLive);
        settings.Changed += (_, _) => _ui.Post(RefreshLive);
        RefreshLive();
    }

    [ObservableProperty]
    public partial TrayPill OutlookPill { get; private set; } = new(Strings.HealthShort(null), TrayTone.Neutral);

    [ObservableProperty]
    public partial string OutlookText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial TrayPill ServerPill { get; private set; } = new(string.Empty, TrayTone.Ok);

    [ObservableProperty]
    public partial int CallsToday { get; private set; }

    [ObservableProperty]
    public partial int Errors24Hours { get; private set; }

    [ObservableProperty]
    public partial int PendingApprovals { get; private set; }

    [ObservableProperty]
    public partial string VisibleAccounts { get; private set; } = "–";

    [ObservableProperty]
    public partial int ActiveClients { get; private set; }

    /// <summary>Names of the clients connected right now (from their handshake).</summary>
    [ObservableProperty]
    public partial string ConnectedClients { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ClientsToday { get; private set; } = string.Empty;

    public ObservableCollection<OverviewHint> Hints { get; } = [];

    /// <summary>Every client of the page MCP clients, whether set up or not.</summary>
    public ObservableCollection<OverviewClient> Clients { get; } = [];

    public void OnShown()
    {
        RefreshLive();
        _ = LoadAsync();
    }

    private void RefreshLive()
    {
        var state = _health.State;
        OutlookPill = new TrayPill(Strings.HealthShort(state), state switch
        {
            AdapterState.Ready => TrayTone.Ok,
            null => TrayTone.Neutral,
            AdapterState.SecurityPrompt => TrayTone.Attention,
            _ => TrayTone.Error,
        });
        OutlookText = Strings.Health(state);
        ActiveClients = _server.ActiveSessions;
        var names = _session.ActiveClients;
        ConnectedClients = names.Count == 0 ? Strings.Text("OverviewNoClients") : string.Join(", ", names);
        PendingApprovals = _approvals.PendingCount;
        ServerPill = _settings.Current.ReadOnly
            ? new TrayPill(Strings.Text("OverviewServerReadOnly"), TrayTone.Attention)
            : new TrayPill(Strings.Text("OverviewServerRunning"), TrayTone.Ok);
        BuildHints();
    }

    private async Task LoadAsync()
    {
        try
        {
            var now = _time.GetUtcNow();
            var entries = await _audit.ReadAsync(now.AddDays(-1).AddHours(-1), 5000, CancellationToken.None).ConfigureAwait(true);
            var figures = AuditQuery.Figures(entries, now, TimeZoneInfo.Local);
            CallsToday = figures.CallsToday;
            Errors24Hours = figures.Errors24Hours;
            var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
            var midnight = new DateTimeOffset(local.Date, local.Offset);
            var names = entries.Where(e => e.Time >= midnight).Select(e => e.Client).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
            ClientsToday = names.Count == 0 ? Strings.Text("OverviewNoClientsToday") : string.Join(", ", names);
        }
        catch (SqliteException)
        {
            ClientsToday = Strings.Text("OverviewAuditUnreadable");
        }

        if (_adapters.Adapter is { } adapter && _health.State == AdapterState.Ready)
        {
            try
            {
                var accounts = await adapter.Mail.ListAccountsAsync(CancellationToken.None).ConfigureAwait(true);
                var visibility = new SettingsAccountVisibility(() => _settings.Current);
                VisibleAccounts = Strings.Text("OverviewAccountsFormat", accounts.Count(visibility.IsMailVisible), accounts.Count);
            }
            catch (OutlookException)
            {
                VisibleAccounts = "–";
            }
        }

        BuildHints();
    }

    private void BuildHints()
    {
        Hints.Clear();
        var state = _health.State;
        if (state == AdapterState.NewOutlookOnly)
        {
            Hints.Add(new OverviewHint(Strings.Text("HintNewOutlook"), TrayTone.Error));
        }
        else if (state is { } s && s != AdapterState.Ready)
        {
            Hints.Add(new OverviewHint(Strings.Health(s), TrayTone.Error));
        }

        var states = _clients.DetectAll();
        Clients.Clear();
        foreach (var client in states)
        {
            Clients.Add(RowOf(client, _session.ActiveClients));
        }

        var moved = states.Where(c => c.PointsElsewhere(_clients.ExePath)).ToList();
        if (moved.Count > 0)
        {
            Hints.Add(new OverviewHint(
                Strings.Text("HintFolderMovedFormat", string.Join(", ", moved.Select(c => c.Name))),
                TrayTone.Attention, Strings.Text("HintRegisterAgain"), RegisterAgainCommand));
        }

        if (_settings.BrokenBackup is { } backup)
        {
            Hints.Add(new OverviewHint(Strings.Text("HintSettingsBrokenFormat", backup), TrayTone.Attention));
        }

        if (_settings.Current.ReadOnly)
        {
            Hints.Add(new OverviewHint(Strings.Text("HintReadOnly"), TrayTone.Attention, Strings.Text("HintOpenPermissions"), OpenPermissionsCommand));
        }

        if (_approvals.PendingCount > 0)
        {
            Hints.Add(new OverviewHint(Strings.Pending(_approvals.PendingCount), TrayTone.Attention, Strings.Text("HintShowApprovals"), ShowApprovalsCommand));
        }
    }

    internal static OverviewClient RowOf(ClientState client, IReadOnlyList<string> connected) =>
        connected.Any(name => ClientSetupService.Matches(client.Kind, name))
            ? new(client.Kind, client.Name, Strings.Text("OverviewClientConnected"), new TrayPill(Strings.Text("OverviewClientActive"), TrayTone.Ok))
            : client.IsConfigured
                ? new(client.Kind, client.Name, Strings.Text("OverviewClientIdle"), new TrayPill(Strings.Text("ClientStatusSetUp"), TrayTone.Ok))
                : new(client.Kind, client.Name, Strings.Text("ClientStatusNotSetUp"), new TrayPill(Strings.Text("ClientStatusNotSetUp"), TrayTone.Neutral));

    /// <summary>Writes every entry that points to another folder again (ui spec: moved folder).</summary>
    [RelayCommand]
    private async Task RegisterAgainAsync()
    {
        foreach (var client in _clients.DetectAll().Where(c => c.PointsElsewhere(_clients.ExePath)))
        {
            try
            {
                switch (client.Kind)
                {
                    case ClientKind.ClaudeDesktop:
                        _clients.WriteClaudeDesktop();
                        break;
                    case ClientKind.CopilotCli:
                        _clients.WriteCopilotCli();
                        break;
                    case ClientKind.OpenCode:
                        _clients.WriteOpenCode();
                        break;
                    case ClientKind.VsCode:
                        _clients.WriteVsCode();
                        break;
                    case ClientKind.ClaudeCode:
                        await ClientSetupService.RemoveFromClaudeCodeAsync().ConfigureAwait(true);
                        await _clients.AddToClaudeCodeAsync().ConfigureAwait(true);
                        break;
                }
            }
            catch (Exception ex) when (ex is ClientConfigException or System.IO.IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Hints.Add(new OverviewHint(Strings.Text("ClientsFailedFormat", client.Name, ex.Message), TrayTone.Error));
                return;
            }
        }

        BuildHints();
    }

    [RelayCommand]
    private void OpenClients() => _window.Value.Show(PageKey.Clients);

    [RelayCommand]
    private void OpenPermissions() => _window.Value.Show(PageKey.Permissions);

    [RelayCommand]
    private void ShowApprovals() => _approvals.ShowAll();
}
