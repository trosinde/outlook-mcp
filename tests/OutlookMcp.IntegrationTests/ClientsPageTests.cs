using OutlookMcp.Core.Clients;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Pages;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.IntegrationTests;

/// <summary>Page MCP clients (change unify-client-setup): tool cards, CLI | Desktop toggle, folded prompt, OpenCode, remove.</summary>
[Trait("Category", "Process")]
public sealed class ClientsPageTests : IDisposable
{
    private readonly string _dir = Path.Join(Path.GetTempPath(), "outlookmcp-clients-page", Guid.NewGuid().ToString("N"));
    private readonly ClientSetupService _setup;
    private string? _clipboard;

    public ClientsPageTests()
    {
        Directory.CreateDirectory(_dir);
        _setup = new(new ClientEnvironment(Path.Join(_dir, "Roaming"), _dir, Path.Join(_dir, "OutlookMcp", "current", "OutlookMcp.exe")));
    }

    private ClientsViewModel Page(bool firstStart = false, bool isInstalled = true, string? folder = null) =>
        new(_setup, new ManagerEnvironment(Path.Join(_dir, "OutlookMcp", "current", "OutlookMcpManager.exe"), firstStart), isInstalled)
        {
            SetClipboard = text => _clipboard = text,
            PickFolder = () => folder,
        };

    private static void Click(ClientCard card, string action) => card.Actions.Single(a => a.Text == action).Command.Execute(null);

    [Fact]
    public void Three_tools_start_on_the_cli_side_and_toggle()
    {
        var page = Page();
        Assert.Equal(["Claude", "GitHub Copilot", "OpenCode"], page.Tools.Select(t => t.Name));
        Assert.Equal(
            [("Claude Code", "Claude Desktop"), ("Copilot CLI", "VS Code"), ("OpenCode", "OpenCode Desktop")],
            page.Tools.Select(t => (t.Cli.Name, t.Desktop.Name)));
        Assert.All(page.Tools, t => Assert.Same(t.Cli, t.Active));
        Assert.All(page.Tools, t => Assert.Equal(("CLI", "Desktop"), (t.Cli.Badge, t.Desktop.Badge)));

        var claude = page.Tools[0];
        claude.IsDesktop = true;
        Assert.False(claude.IsCli);
        Assert.Same(claude.Desktop, claude.Active);
        claude.IsCli = true;
        Assert.Same(claude.Cli, claude.Active);
    }

    [Fact]
    public void Prompt_is_folded_and_copy_works_folded()
    {
        var page = Page();
        Assert.All(page.Cards, c => Assert.False(c.IsPromptOpen));
        var copilot = page.Tools[1].Cli;
        Assert.Equal("Show prompt", copilot.PromptToggleText);

        copilot.CopyPromptCommand.Execute(null);
        Assert.Equal(_setup.Prompt(ClientKind.CopilotCli), _clipboard);
        Assert.False(copilot.IsPromptOpen);

        copilot.TogglePromptCommand.Execute(null);
        Assert.True(copilot.IsPromptOpen);
        Assert.Equal("Hide prompt", copilot.PromptToggleText);
    }

    [Fact]
    public void Every_side_has_its_actions()
    {
        var page = Page();
        string[] Texts(ClientCard c) => [.. c.Actions.Select(a => a.Text)];
        Assert.Equal(["Run", "Copy command", "Remove"], Texts(page.Tools[0].Cli));
        Assert.Equal(["Write to config", "Remove"], Texts(page.Tools[0].Desktop));
        Assert.Equal(["Write to config", "Copy command", "Remove"], Texts(page.Tools[1].Cli));
        Assert.Equal(["User mcp.json", "Workspace .vscode/mcp.json …", "Remove"], Texts(page.Tools[1].Desktop));
        Assert.Equal(["Write to config", "Copy JSON", "Remove"], Texts(page.Tools[2].Cli));
        Assert.Equal(["Copy config path"], Texts(page.Tools[2].Desktop));
    }

    [Fact]
    public void Write_and_remove_update_status_and_message()
    {
        var page = Page();
        var copilot = page.Tools[1].Cli;
        var remove = copilot.Actions.Single(a => a.Text == "Remove").Command;
        Assert.Equal(("not set up", TrayTone.Neutral), (copilot.Status.Text, copilot.Status.Tone));
        Assert.False(remove.CanExecute(null));

        Click(copilot, "Write to config");
        Assert.Equal(("set up", TrayTone.Ok), (copilot.Status.Text, copilot.Status.Tone));
        Assert.StartsWith("Added to " + _setup.CopilotCliConfig, page.Message, StringComparison.Ordinal);
        Assert.True(remove.CanExecute(null));

        remove.Execute(null);
        Assert.Equal("not set up", copilot.Status.Text);
        Assert.StartsWith("Removed from " + _setup.CopilotCliConfig, page.Message, StringComparison.Ordinal);
        Assert.False(remove.CanExecute(null));
    }

    [Fact]
    public void Faulty_file_is_red_and_not_changed()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_setup.ClaudeDesktopConfig)!);
        File.WriteAllText(_setup.ClaudeDesktopConfig, "{ \"mcpServers\": ");
        var page = Page();
        var desktop = page.Tools[0].Desktop;
        Assert.Equal(("File faulty", TrayTone.Error), (desktop.Status.Text, desktop.Status.Tone));
        Assert.True(desktop.HasWarning);

        Click(desktop, "Write to config");
        Assert.StartsWith("Not added. The file was not changed.", page.Message, StringComparison.Ordinal);
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(_setup.ClaudeDesktopConfig));
    }

    [Fact]
    public void Workspace_file_is_written_to_the_chosen_folder_only()
    {
        Click(Page().Tools[1].Desktop, "Workspace .vscode/mcp.json …");
        Assert.Empty(Directory.GetFiles(_dir, "mcp.json", SearchOption.AllDirectories));

        Click(Page(folder: Path.Join(_dir, "work")).Tools[1].Desktop, "Workspace .vscode/mcp.json …");
        Assert.Equal([Path.Join(_dir, "work", ".vscode", "mcp.json")], Directory.GetFiles(_dir, "mcp.json", SearchOption.AllDirectories));
    }

    [Fact]
    public void Opencode_windows_wsl_switch()
    {
        var page = Page();
        var openCode = page.Tools[2].Cli;
        Assert.True(openCode.HasPlatformSwitch);
        Assert.True(openCode.IsWindows);
        Assert.Equal(_setup.Snippet(ClientKind.OpenCode), openCode.Snippet);
        Assert.DoesNotContain(page.Cards, c => c != openCode && c.HasPlatformSwitch);

        openCode.IsWsl = true;
        Assert.Contains(_setup.WslExePath, openCode.Snippet, StringComparison.Ordinal);
        Assert.Equal("~/.config/opencode/opencode.json (in WSL) · the Manager cannot write into WSL", openCode.Location);
        Assert.Equal(["Copy JSON"], openCode.Actions.Select(a => a.Text));
        Assert.Equal("copy to set up", openCode.Status.Text);
        openCode.CopyPromptCommand.Execute(null);
        Assert.Equal(_setup.Prompt(ClientKind.OpenCodeWsl), _clipboard);

        openCode.IsWindows = true;
        Assert.Equal("not set up", openCode.Status.Text);
    }

    [Fact]
    public void Opencode_entry_on_both_levels_is_check()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_setup.OpenCodeConfig)!);
        File.WriteAllText(_setup.OpenCodeConfig, """
            { "mcp": { "outlook": { "command": ["OutlookMcp.exe"] }, "servers": { "outlook": { "command": ["OutlookMcp.exe"] } } } }
            """);
        var page = Page();
        var openCode = page.Tools[2].Cli;
        Assert.Equal(("check", TrayTone.Attention), (openCode.Status.Text, openCode.Status.Tone));
        Assert.Equal(ClientSetupService.OpenCodeDuplicateWarning, openCode.Warning);
        Assert.Equal(TrayTone.Attention, page.Tools[2].Desktop.Status.Tone);
    }

    [Fact]
    public void Opencode_desktop_has_no_prompt_and_mirrors_the_status()
    {
        var page = Page();
        var desktop = page.Tools[2].Desktop;
        Assert.True(desktop.IsInfoOnly);
        Assert.False(desktop.HasPrompt);
        Assert.False(desktop.HasSnippet);
        Assert.Equal("No config of its own: uses the configuration of the OpenCode server it connects to (Windows or WSL).", desktop.Location);
        Assert.DoesNotContain(desktop, page.Cards);
        Assert.Equal(("uses OpenCode config", TrayTone.Neutral), (desktop.Status.Text, desktop.Status.Tone));

        Click(page.Tools[2].Cli, "Write to config");
        Assert.Equal("set up · format 1.x", page.Tools[2].Cli.Status.Text);
        Assert.Equal(("uses OpenCode config", TrayTone.Ok), (desktop.Status.Text, desktop.Status.Tone));
    }

    [Fact]
    public void Path_note_test_question_and_welcome_banner()
    {
        Assert.StartsWith("The path stays the same after updates.", Page().PathNote, StringComparison.Ordinal);
        Assert.StartsWith("Portable: the path changes when the folder is moved", Page(isInstalled: false).PathNote, StringComparison.Ordinal);
        Assert.All(Page().Cards, c => Assert.Equal("Test question after the restart: “Which unread mails from today need an answer from me?”", c.TestQuestion));

        Assert.False(Page().ShowWelcome);
        var first = Page(firstStart: true);
        Assert.True(first.ShowWelcome);
        first.DismissWelcomeCommand.Execute(null);
        Assert.False(first.ShowWelcome);

        first.CopyPathCommand.Execute(null);
        Assert.Equal(_setup.ExePath, _clipboard);
    }

    [Fact]
    public void Overview_row_is_active_set_up_or_not_set_up()
    {
        _setup.WriteCopilotCli();
        var rows = _setup.DetectAll().Select(s => OverviewViewModel.RowOf(s, ["claude-code"])).ToList();
        Assert.Equal(
            [("Claude Code", "active"), ("Claude Desktop", "not set up"), ("GitHub Copilot CLI", "set up"), ("VS Code / Copilot", "not set up"), ("OpenCode", "not set up")],
            rows.Select(r => (r.Name, r.Status.Text)));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
