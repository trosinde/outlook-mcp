using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using OutlookMcp.Core.Clients;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Pages;

/// <summary>A button of a side.</summary>
internal sealed record ClientAction(string Text, ICommand Command, bool IsPrimary = false);

/// <summary>Location, entry and prompt of a side; OpenCode has one for Windows and one for WSL.</summary>
internal sealed record ClientVariant(string Location, string? Snippet, string? Prompt, IReadOnlyList<ClientAction> Actions);

/// <summary>One side of a tool card: the command-line or the desktop variant of a tool.</summary>
/// <param name="kind">Client this side sets up; null for OpenCode Desktop, which has no configuration of its own.</param>
/// <param name="wsl">Second variant with the switch "Windows | WSL" (OpenCode only).</param>
internal sealed partial class ClientCard(ClientKind? kind, string name, bool isDesktop, ClientVariant windows, ClientVariant? wsl, Action<string> copy)
    : ObservableObject
{
    public ClientKind? Kind { get; } = kind;

    public string Name { get; } = name;

    public string Badge { get; } = Strings.Text(isDesktop ? "ClientsBadgeDesktop" : "ClientsBadgeCli");

    /// <summary>OpenCode Desktop: only status and explanation, no entry and no prompt.</summary>
    public bool IsInfoOnly => Kind is null;

    public bool HasPrompt => !IsInfoOnly;

    public bool HasPlatformSwitch => wsl is not null;

    /// <summary>Show the WSL variant: entry with the /mnt/… path, WSL prompt, only "Copy JSON".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWindows), nameof(Location), nameof(Snippet), nameof(Prompt), nameof(Actions), nameof(Status), nameof(Warning), nameof(HasWarning))]
    public partial bool IsWsl { get; set; }

    public bool IsWindows
    {
        get => !IsWsl;
        set => IsWsl = !value;
    }

    private ClientVariant Variant => IsWsl && wsl is not null ? wsl : windows;

    public string Location => Variant.Location;

    /// <summary>Command or entry; null when the side has none.</summary>
    public string? Snippet => Variant.Snippet;

    public bool HasSnippet => Snippet is not null;

    public string? Prompt => Variant.Prompt;

    public IReadOnlyList<ClientAction> Actions => Variant.Actions;

    public string PromptTarget { get; } = kind is { } k ? ClientSetupService.PromptTarget(k) : string.Empty;

    public string TestQuestion { get; } = ClientSetupService.TestQuestion;

    /// <summary>Status of the Windows file, also while the WSL variant is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    public partial TrayPill WindowsStatus { get; set; } = new(Strings.Text("ClientStatusNotSetUp"), TrayTone.Neutral);

    public TrayPill Status => IsWsl ? new TrayPill(Strings.Text("ClientStatusCopy"), TrayTone.Neutral) : WindowsStatus;

    /// <summary>Hint when the side needs attention: file faulty, entry twice, CLI missing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Warning), nameof(HasWarning))]
    public partial string? WindowsWarning { get; set; }

    public string? Warning => IsWsl ? null : WindowsWarning;

    public bool HasWarning => Warning is not null;

    [ObservableProperty]
    public partial bool IsConfigured { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PromptToggleText))]
    public partial bool IsPromptOpen { get; private set; }

    public string PromptToggleText => Strings.Text(IsPromptOpen ? "ClientsHidePrompt" : "ClientsShowPrompt");

    [RelayCommand]
    private void TogglePrompt() => IsPromptOpen = !IsPromptOpen;

    [RelayCommand]
    private void CopyPrompt() => copy(Prompt ?? string.Empty);
}

/// <summary>One tool (Claude, GitHub Copilot, OpenCode) with a toggle between its command-line and desktop side.</summary>
internal sealed partial class ToolCard(string name, ClientCard cli, ClientCard desktop) : ObservableObject
{
    public string Name { get; } = name;

    public ClientCard Cli { get; } = cli;

    public ClientCard Desktop { get; } = desktop;

    /// <summary>False: the command-line side is shown (start).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCli), nameof(Active))]
    public partial bool IsDesktop { get; set; }

    public bool IsCli
    {
        get => !IsDesktop;
        set => IsDesktop = !value;
    }

    public ClientCard Active => IsDesktop ? Desktop : Cli;
}

/// <summary>
/// Page MCP clients (artboards 3 and 9, spec client-setup): one card per tool, entry by click with backup, remove,
/// setup prompt to copy. On first start a welcome banner above the cards offers to register Claude Code.
/// </summary>
internal sealed partial class ClientsViewModel : ObservableObject, IPage
{
    private readonly ClientSetupService _setup;
    private readonly ClientCard _claudeCode;
    private readonly ClientCard _openCode;
    private readonly ClientCard _openCodeDesktop;

    public ClientsViewModel(ClientSetupService setup, ManagerEnvironment environment, bool isInstalled)
    {
        _setup = setup;
        ShowWelcome = environment.FirstStart;
        PathNote = Strings.Text(isInstalled ? "ClientsPathNote" : "ClientsPathNotePortable");

        _claudeCode = Side(ClientKind.ClaudeCode, "Claude Code", isDesktop: false, Strings.Text("ClientsLocationClaudeCode"),
            new ClientAction(Strings.Text("ClientsRun"), RunClaudeCodeCommand, IsPrimary: true),
            CopyAction("ClientsCopyCommand", setup.ClaudeCodeCommand));
        var claudeDesktop = Side(ClientKind.ClaudeDesktop, "Claude Desktop", isDesktop: true, $"{setup.ClaudeDesktopConfig} · “mcpServers”",
            WriteAction("ClientsWrite", setup.WriteClaudeDesktop));
        var copilotCli = Side(ClientKind.CopilotCli, "Copilot CLI", isDesktop: false, $"{setup.CopilotCliConfig} · “mcpServers”",
            WriteAction("ClientsWrite", setup.WriteCopilotCli),
            CopyAction("ClientsCopyCommand", setup.CopilotCliCommand));
        var vsCode = Side(ClientKind.VsCode, "VS Code", isDesktop: true, $"{setup.VsCodeUserConfig} · “servers”",
            WriteAction("ClientsWriteUser", () => setup.WriteVsCode()),
            new ClientAction(Strings.Text("ClientsWriteWorkspace"), WriteWorkspaceCommand));
        var wslSnippet = setup.Snippet(ClientKind.OpenCodeWsl);
        var wsl = new ClientVariant(Strings.Text("ClientsLocationWslFormat", ClientSetupService.OpenCodeWslConfig), wslSnippet, setup.Prompt(ClientKind.OpenCodeWsl),
            [CopyAction("ClientsCopyJson", wslSnippet, isPrimary: true)]);
        _openCode = Side(ClientKind.OpenCode, "OpenCode", isDesktop: false, setup.OpenCodeConfig, wsl,
            WriteAction("ClientsWrite", setup.WriteOpenCode),
            CopyAction("ClientsCopyJson", setup.Snippet(ClientKind.OpenCode)));
        _openCodeDesktop = new ClientCard(null, "OpenCode Desktop", isDesktop: true,
            new ClientVariant(Strings.Text("ClientsOpenCodeDesktop"), null, null, [CopyAction("ClientsCopyConfigPath", setup.OpenCodeConfig)]), null, Copy);

        Tools =
        [
            new ToolCard("Claude", _claudeCode, claudeDesktop),
            new ToolCard("GitHub Copilot", copilotCli, vsCode),
            new ToolCard("OpenCode", _openCode, _openCodeDesktop),
        ];
        Cards = [_claudeCode, claudeDesktop, copilotCli, vsCode, _openCode];
        Refresh();
    }

    /// <summary>The three tool cards of the page.</summary>
    public IReadOnlyList<ToolCard> Tools { get; }

    /// <summary>All sides that set up a client (without OpenCode Desktop), in page order.</summary>
    public IReadOnlyList<ClientCard> Cards { get; }

    public string ExePath => _setup.ExePath;

    public string ProgramName => Path.GetFileName(_setup.ExePath);

    public string PathNote { get; }

    /// <summary>Replaced in tests: the clipboard needs an STA thread, the folder dialog a user.</summary>
    internal Action<string> SetClipboard { get; init; } = Clipboard.SetText;

    internal Func<string?> PickFolder { get; init; } = () =>
    {
        var dialog = new OpenFolderDialog { Title = Strings.Text("ClientsPickWorkspace") };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    };

    [ObservableProperty]
    public partial bool ShowWelcome { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public void OnShown() => Refresh();

    internal void Refresh()
    {
        foreach (var state in _setup.DetectAll())
        {
            var card = Cards.First(c => c.Kind == state.Kind);
            card.IsConfigured = state.IsConfigured;
            card.WindowsStatus = StatusOf(state);
            card.WindowsWarning = state.Problem ?? state.Warning
                ?? (state.Kind == ClientKind.CopilotCli && ClientSetupService.FindCopilotCli() is null ? ClientSetupService.CopilotCliMissing : null);
        }

        // OpenCode Desktop has no file of its own; a faulty file is already red on the OpenCode side.
        var tone = _openCode.WindowsStatus.Tone;
        _openCodeDesktop.WindowsStatus = new TrayPill(Strings.Text("ClientStatusOpenCodeDesktop"), tone == TrayTone.Error ? TrayTone.Neutral : tone);
    }

    private static TrayPill StatusOf(ClientState state) => state switch
    {
        { Problem: not null } => new TrayPill(Strings.Text("ClientStatusFaulty"), TrayTone.Error),
        { Warning: not null } => new TrayPill(Strings.Text("ClientStatusCheck"), TrayTone.Attention),
        { IsConfigured: false } => new TrayPill(Strings.Text("ClientStatusNotSetUp"), TrayTone.Neutral),
        { Detail: { } detail } => new TrayPill(Strings.Text("ClientStatusSetUpFormat", detail), TrayTone.Ok),
        _ => new TrayPill(Strings.Text("ClientStatusSetUp"), TrayTone.Ok),
    };

    private ClientCard Side(ClientKind kind, string name, bool isDesktop, string location, params ReadOnlySpan<ClientAction> actions) =>
        Side(kind, name, isDesktop, location, wsl: null, actions);

    /// <summary>A side with its own actions followed by "Remove", which is enabled while the entry exists.</summary>
    private ClientCard Side(ClientKind kind, string name, bool isDesktop, string location, ClientVariant? wsl, params ReadOnlySpan<ClientAction> actions)
    {
        ClientCard? card = null;
        var remove = new AsyncRelayCommand(() => RemoveAsync(kind), () => card?.IsConfigured == true);
        card = new ClientCard(kind, name, isDesktop,
            new ClientVariant(location, _setup.Snippet(kind), _setup.Prompt(kind), [.. actions, new ClientAction(Strings.Text("ClientsRemove"), remove)]), wsl, Copy);
        card.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ClientCard.IsConfigured))
            {
                remove.NotifyCanExecuteChanged();
            }
        };
        return card;
    }

    private ClientAction CopyAction(string textKey, string text, bool isPrimary = false) =>
        new(Strings.Text(textKey), new RelayCommand(() => Copy(text)), isPrimary);

    private ClientAction WriteAction(string textKey, Func<ClientWriteResult> write) =>
        new(Strings.Text(textKey), new RelayCommand(() => Write(write)), IsPrimary: true);

    [RelayCommand]
    private void CopyPath() => Copy(_setup.ExePath);

    [RelayCommand]
    private void DismissWelcome() => ShowWelcome = false;

    [RelayCommand]
    private void WriteWorkspace()
    {
        if (PickFolder() is { } folder)
        {
            Write(() => _setup.WriteVsCode(folder));
        }
    }

    /// <summary>"Run" and the welcome banner; an existing entry is replaced, because "claude mcp add" refuses it (design D8).</summary>
    [RelayCommand]
    private Task RunClaudeCodeAsync() => ChangeAsync(async () =>
    {
        if (_claudeCode.IsConfigured)
        {
            await ClientSetupService.RemoveFromClaudeCodeAsync().ConfigureAwait(true);
        }

        var (ok, output) = await _setup.AddToClaudeCodeAsync().ConfigureAwait(true);
        if (ok)
        {
            ShowWelcome = false;
        }

        return ok ? Strings.Text("ClientsAddedClaudeCode") : Strings.Text("ClientsNotAddedFormat", output);
    }, "ClientsNotAddedFormat");

    private void Write(Func<ClientWriteResult> write) => _ = ChangeAsync(
        () =>
        {
            var result = write();
            return Task.FromResult(result.BackupPath is { } backup
                ? Strings.Text("ClientsAddedBackupFormat", result.Path, Path.GetFileName(backup))
                : Strings.Text("ClientsAddedFormat", result.Path));
        }, "ClientsNotAddedFormat");

    private Task RemoveAsync(ClientKind kind) => ChangeAsync(async () =>
    {
        if (kind == ClientKind.ClaudeCode)
        {
            var (ok, output) = await ClientSetupService.RemoveFromClaudeCodeAsync().ConfigureAwait(true);
            return ok ? Strings.Text("ClientsRemovedClaudeCode") : Strings.Text("ClientsNotRemovedFormat", output);
        }

        return _setup.RemoveEntry(kind) is { } result
            ? Strings.Text("ClientsRemovedFormat", result.Path, Path.GetFileName(result.BackupPath ?? string.Empty))
            : string.Empty;
    }, "ClientsNotRemovedFormat");

    /// <summary>Runs a change, shows its result or the reason it failed, and reads the status again.</summary>
    private async Task ChangeAsync(Func<Task<string>> change, string failedKey)
    {
        IsBusy = true;
        try
        {
            Message = await change().ConfigureAwait(true);
        }
        catch (ClientConfigException ex)
        {
            Message = Strings.Text(failedKey, Strings.Text("ClientsFileUnchangedFormat", ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Message = Strings.Text(failedKey, ex.Message);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    private void Copy(string text)
    {
        try
        {
            SetClipboard(text);
            Message = Strings.Text("ClientsCopied");
        }
        catch (COMException ex)
        {
            Message = ex.Message;
        }
    }
}
