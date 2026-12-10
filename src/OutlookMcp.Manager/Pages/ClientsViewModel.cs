using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Clients;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Pages;

/// <summary>One MCP client on the page (artboard 3).</summary>
internal sealed partial class ClientCard : ObservableObject
{
    private readonly ClientsViewModel _page;

    public ClientCard(ClientsViewModel page, ClientKind kind, ClientSetupService setup)
    {
        _page = page;
        Kind = kind;
        Name = ClientSetupService.DisplayName(kind);
        Snippet = setup.Snippet(kind);
        Prompt = setup.Prompt(kind);
        PromptTarget = ClientSetupService.PromptTarget(kind);
        Description = Strings.Text("ClientDescription_" + kind);
    }

    public ClientKind Kind { get; }

    public string Name { get; }

    public string Description { get; }

    public string Snippet { get; }

    public string Prompt { get; }

    public string PromptTarget { get; }

    /// <summary>OpenCode runs in WSL; the Manager cannot write its file.</summary>
    public bool CanRegister => Kind != ClientKind.OpenCodeWsl;

    [ObservableProperty]
    public partial TrayPill Status { get; private set; } = new(string.Empty, TrayTone.Neutral);

    [ObservableProperty]
    public partial string? ConfigPath { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool IsConfigured { get; private set; }

    public void Update(ClientState state, string currentExe)
    {
        ConfigPath = state.ConfigPath;
        IsConfigured = state.IsConfigured;
        Status = state switch
        {
            { Kind: ClientKind.OpenCodeWsl } => new TrayPill(Strings.Text("ClientStatusManual"), TrayTone.Neutral),
            { Problem: { } problem } => new TrayPill(Strings.Text("ClientStatusProblemFormat", problem), TrayTone.Error),
            _ when state.PointsElsewhere(currentExe) => new TrayPill(Strings.Text("ClientStatusMoved"), TrayTone.Attention),
            { IsConfigured: true } => new TrayPill(Strings.Text("ClientStatusRegistered"), TrayTone.Ok),
            _ => new TrayPill(Strings.Text("ClientStatusNotRegistered"), TrayTone.Neutral),
        };
    }

    [RelayCommand]
    private Task RegisterAsync() => _page.RegisterAsync(this);

    [RelayCommand(CanExecute = nameof(IsConfigured))]
    private Task RemoveAsync() => _page.RemoveAsync(this);

    [RelayCommand]
    private void CopySnippet() => _page.Copy(Snippet);

    [RelayCommand]
    private void CopyPrompt() => _page.Copy(Prompt);
}

/// <summary>
/// Page MCP clients (artboards 3 and 9): register by click with backup, remove, copy snippet or prompt.
/// On first start a welcome banner offers to register Claude Code (no setup wizard, owner decision 2026-12-10).
/// </summary>
internal sealed partial class ClientsViewModel : ObservableObject, IPage
{
    private readonly ClientSetupService _setup;

    public ClientsViewModel(ClientSetupService setup, ManagerEnvironment environment)
    {
        _setup = setup;
        ShowWelcome = environment.FirstStart;
        foreach (var kind in new[] { ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.VsCode, ClientKind.OpenCodeWsl })
        {
            Cards.Add(new ClientCard(this, kind, setup));
        }

        Refresh();
    }

    public ObservableCollection<ClientCard> Cards { get; } = [];

    public string ExePath => _setup.ExePath;

    public IReadOnlyList<string> TryIt { get; } = ClientSetupService.TryIt;

    [ObservableProperty]
    public partial bool ShowWelcome { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public void OnShown() => Refresh();

    [RelayCommand]
    private void Refresh()
    {
        foreach (var card in Cards)
        {
            card.Update(_setup.Detect(card.Kind), _setup.ExePath);
        }
    }

    [RelayCommand]
    private Task RegisterClaudeCodeAsync() => RegisterAsync(Cards[0]);

    [RelayCommand]
    private void DismissWelcome() => ShowWelcome = false;

    internal async Task RegisterAsync(ClientCard card)
    {
        IsBusy = true;
        try
        {
            switch (card.Kind)
            {
                case ClientKind.ClaudeCode:
                    if (card.IsConfigured)
                    {
                        await ClientSetupService.RemoveFromClaudeCodeAsync().ConfigureAwait(true);
                    }

                    var (ok, output) = await _setup.AddToClaudeCodeAsync().ConfigureAwait(true);
                    Message = ok ? Strings.Text("ClientsRegisteredClaudeCode") : Strings.Text("ClientsFailedFormat", card.Name, output);
                    if (ok)
                    {
                        ShowWelcome = false;
                    }

                    break;
                case ClientKind.ClaudeDesktop:
                    Message = Written(card, _setup.WriteClaudeDesktop());
                    break;
                case ClientKind.VsCode:
                    Message = Written(card, _setup.WriteVsCode());
                    break;
                default:
                    Copy(card.Snippet);
                    break;
            }
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Message = Strings.Text("ClientsFailedFormat", card.Name, ex.Message);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    internal async Task RemoveAsync(ClientCard card)
    {
        IsBusy = true;
        try
        {
            if (card.Kind == ClientKind.ClaudeCode)
            {
                var (ok, output) = await ClientSetupService.RemoveFromClaudeCodeAsync().ConfigureAwait(true);
                Message = ok ? Strings.Text("ClientsRemovedFormat", card.Name, "–") : Strings.Text("ClientsFailedFormat", card.Name, output);
            }
            else if (_setup.RemoveEntry(card.Kind) is { } result)
            {
                Message = Strings.Text("ClientsRemovedFormat", card.Name, result.BackupPath ?? "–");
            }
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Message = Strings.Text("ClientsFailedFormat", card.Name, ex.Message);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    internal void Copy(string text)
    {
        try
        {
            Clipboard.SetText(text);
            Message = Strings.Text("ClientsCopied");
        }
        catch (COMException ex)
        {
            Message = ex.Message;
        }
    }

    private static string Written(ClientCard card, ClientWriteResult result) =>
        result.BackupPath is { } backup
            ? Strings.Text("ClientsWrittenBackupFormat", card.Name, result.Path, backup)
            : Strings.Text("ClientsWrittenFormat", card.Name, result.Path);
}
