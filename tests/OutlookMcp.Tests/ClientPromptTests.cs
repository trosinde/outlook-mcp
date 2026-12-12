using OutlookMcp.Core.Clients;

namespace OutlookMcp.Tests;

/// <summary>Setup prompts, their targets and the test question (change unify-client-setup).</summary>
public sealed class ClientPromptTests
{
    private static readonly ClientSetupService Setup = new(new ClientEnvironment(
        @"C:\Users\max.muster\AppData\Roaming", @"C:\Users\max.muster", @"C:\Users\max.muster\AppData\Local\OutlookMcp\current\OutlookMcp.exe"));

    public static TheoryData<ClientKind> All => [.. Enum.GetValues<ClientKind>()];

    [Fact]
    public void Claude_code_prompt_runs_add_and_checks_list()
    {
        var p = Setup.Prompt(ClientKind.ClaudeCode);
        Assert.Contains(Setup.ClaudeCodeCommand, p, StringComparison.Ordinal);
        Assert.Contains("claude mcp remove --scope user outlook", p, StringComparison.Ordinal);
        Assert.Contains("claude mcp list", p, StringComparison.Ordinal);
        Assert.Contains("Do not add any account data or mail addresses – Outlook MCP Manager manages them.", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Claude Code", ClientSetupService.PromptTarget(ClientKind.ClaudeCode));
    }

    [Fact]
    public void Copilot_cli_prompt_runs_add_and_checks_list()
    {
        var p = Setup.Prompt(ClientKind.CopilotCli);
        Assert.Contains(Setup.CopilotCliCommand, p, StringComparison.Ordinal);
        Assert.Contains("~/.copilot/mcp-config.json", p, StringComparison.Ordinal);
        Assert.Contains("copilot mcp list", p, StringComparison.Ordinal);
        Assert.Contains("account data or mail addresses", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Copilot CLI", ClientSetupService.PromptTarget(ClientKind.CopilotCli));
    }

    [Fact]
    public void Desktop_prompt_is_for_an_assistant_with_file_access()
    {
        var p = Setup.Prompt(ClientKind.ClaudeDesktop);
        Assert.Contains("claude_desktop_config.json", p, StringComparison.Ordinal);
        Assert.Contains("“mcpServers”", p, StringComparison.Ordinal);
        Assert.Equal("for an assistant with file access (e.g. Claude Code)", ClientSetupService.PromptTarget(ClientKind.ClaudeDesktop));
    }

    [Fact]
    public void Vscode_prompt_uses_user_mcp_json()
    {
        var p = Setup.Prompt(ClientKind.VsCode);
        Assert.Contains(Setup.VsCodeUserConfig, p, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"stdio\"", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Copilot Chat in agent mode", ClientSetupService.PromptTarget(ClientKind.VsCode));
    }

    [Fact]
    public void Opencode_prompt_checks_version_and_keeps_both_formats()
    {
        var p = Setup.Prompt(ClientKind.OpenCode);
        Assert.StartsWith("First run opencode --version.", p, StringComparison.Ordinal);
        Assert.Contains(Setup.OpenCodeConfig, p, StringComparison.Ordinal);
        Assert.Contains("\"outlook\": " + Setup.OpenCodeEntry().ToJsonString(), p, StringComparison.Ordinal);
        Assert.Contains("with OpenCode 1.x the entry belongs directly under “mcp”, with OpenCode 2.x under “mcp” → “servers”", p, StringComparison.Ordinal);
        Assert.Contains("Do not move other servers between the two levels.", p, StringComparison.Ordinal);
        Assert.Equal("Paste into OpenCode", ClientSetupService.PromptTarget(ClientKind.OpenCode));
    }

    [Fact]
    public void Opencode_wsl_prompt_uses_mnt_path()
    {
        var p = Setup.Prompt(ClientKind.OpenCodeWsl);
        Assert.Contains("~/.config/opencode/opencode.json in WSL", p, StringComparison.Ordinal);
        Assert.Contains("/mnt/c/Users/max.muster/AppData/Local/OutlookMcp/current/OutlookMcp.exe", p, StringComparison.Ordinal);
        Assert.Contains("opencode --version", p, StringComparison.Ordinal);
        Assert.Equal("Paste into OpenCode", ClientSetupService.PromptTarget(ClientKind.OpenCodeWsl));
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Every_prompt_names_the_server_and_no_secret(ClientKind kind)
    {
        var p = Setup.Prompt(kind);
        Assert.Contains("outlook", p, StringComparison.Ordinal);
        Assert.DoesNotContain("@", p, StringComparison.Ordinal);
        Assert.DoesNotContain("http", p, StringComparison.Ordinal);
        if (kind is not (ClientKind.ClaudeCode or ClientKind.CopilotCli))
        {
            Assert.Contains("Make a backup copy of the file first, change nothing else (no tokens, headers or other servers either) and keep the JSON valid.", p, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Test_question() =>
        Assert.Equal("Test question after the restart: “Which unread mails from today need an answer from me?”", ClientSetupService.TestQuestion);
}
