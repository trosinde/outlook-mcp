using System.Text.Json.Nodes;
using OutlookMcp.Core.Clients;

namespace OutlookMcp.Tests;

/// <summary>Change unify-client-setup: Copilot CLI, OpenCode 1.x/2.x on Windows and in WSL, remove, detection by program.</summary>
public sealed class ClientSetupFamilyTests : IDisposable
{
    private readonly string _root = Path.Join(Path.GetTempPath(), "client-family-" + Guid.NewGuid().ToString("N"));

    public ClientSetupFamilyTests() => Directory.CreateDirectory(_root);

    private ClientSetupService Setup(string? exe = null) => new(new ClientEnvironment(
        Path.Join(_root, "Roaming"), _root, exe ?? Path.Join(_root, "Local", "OutlookMcp", "current", "OutlookMcp.exe")));

    private static void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void Copilot_cli_entry_is_written_detected_and_removed()
    {
        var s = Setup();
        Assert.Equal(Path.Join(_root, ".copilot", "mcp-config.json"), s.CopilotCliConfig);
        Assert.False(s.Detect(ClientKind.CopilotCli).IsConfigured);
        Put(s.CopilotCliConfig, """{ "mcpServers": { "other": { "type": "local", "command": "other.exe" } } }""");

        var result = s.WriteCopilotCli();

        var json = JsonNode.Parse(File.ReadAllText(s.CopilotCliConfig))!;
        var entry = json["mcpServers"]!["outlook"]!;
        Assert.Equal("local", entry["type"]!.GetValue<string>());
        Assert.Equal(s.ExePath, entry["command"]!.GetValue<string>());
        Assert.Empty(entry["args"]!.AsArray());
        Assert.Equal("*", entry["tools"]![0]!.GetValue<string>());
        Assert.Equal("other.exe", json["mcpServers"]!["other"]!["command"]!.GetValue<string>());
        Assert.NotNull(result.BackupPath);
        Assert.True(s.Detect(ClientKind.CopilotCli).IsConfigured);

        Assert.NotNull(s.RemoveEntry(ClientKind.CopilotCli));
        Assert.False(s.Detect(ClientKind.CopilotCli).IsConfigured);
        Assert.Contains("\"other\"", File.ReadAllText(s.CopilotCliConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_cli_command_and_cli_detection()
    {
        var s = Setup();
        Assert.Equal($"copilot mcp add outlook -- \"{s.ExePath}\"", s.CopilotCliCommand);
        Assert.Equal(s.CopilotCliCommand, s.Snippet(ClientKind.CopilotCli));
        Assert.Null(ClientSetupService.FindCopilotCli(_root));
        File.WriteAllText(Path.Join(_root, "copilot.cmd"), "");
        Assert.Equal(Path.Join(_root, "copilot.cmd"), ClientSetupService.FindCopilotCli(_root));
    }

    [Fact]
    public void Opencode_new_file_gets_format_1x()
    {
        var s = Setup();
        Assert.EndsWith("opencode.jsonc", s.OpenCodeConfig, StringComparison.Ordinal);
        Assert.Equal(OpenCodeFormat.V1, s.DetectOpenCodeFormat());

        s.WriteOpenCode();

        var json = JsoncEditor.Parse(File.ReadAllText(s.OpenCodeConfig))!;
        Assert.NotNull(json["mcp"]!["outlook"]);
        Assert.Null(json["mcp"]!["servers"]);
        var state = s.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Equal("format 1.x", state.Detail);
        Assert.Equal(s.ExePath, state.ConfiguredCommand);
    }

    [Fact]
    public void Opencode_json_is_used_unless_jsonc_exists()
    {
        var s = Setup();
        Put(Path.Join(_root, ".config", "opencode", "opencode.json"), "{}");
        Assert.EndsWith("opencode.json", s.OpenCodeConfig, StringComparison.Ordinal);
        Put(Path.Join(_root, ".config", "opencode", "opencode.jsonc"), "{}");
        Assert.EndsWith("opencode.jsonc", s.OpenCodeConfig, StringComparison.Ordinal);
    }

    [Fact]
    public void Opencode_2x_file_gets_entry_under_servers_and_keeps_others()
    {
        var s = Setup();
        Put(s.OpenCodeConfig, """
            {
              // comment stays
              "mcp": {
                "servers": {
                  "other": { "type": "local", "command": ["other"] }
                }
              }
            }
            """);
        Assert.Equal(OpenCodeFormat.V2, s.DetectOpenCodeFormat());

        s.WriteOpenCode();

        var text = File.ReadAllText(s.OpenCodeConfig);
        Assert.Contains("// comment stays", text, StringComparison.Ordinal);
        var json = JsoncEditor.Parse(text)!;
        Assert.Equal(s.ExePath, json["mcp"]!["servers"]!["outlook"]!["command"]![0]!.GetValue<string>());
        Assert.NotNull(json["mcp"]!["servers"]!["other"]);
        Assert.Null(json["mcp"]!["outlook"]);
        var state = s.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Null(state.Warning);
        Assert.Equal("format 2.x", state.Detail);
    }

    [Fact]
    public void Opencode_entry_on_both_levels_is_flagged_and_removed_from_both()
    {
        var s = Setup();
        Put(s.OpenCodeConfig, """
            { "mcp": {
              "outlook": { "type": "local", "command": ["C:\\x\\OutlookMcp.exe"] },
              "servers": { "outlook": { "type": "local", "command": ["C:\\x\\OutlookMcp.exe"] }, "other": { "type": "local" } }
            } }
            """);
        Assert.Equal("“outlook” is under “mcp” and under “mcp” → “servers” – keep one", s.Detect(ClientKind.OpenCode).Warning);

        Assert.NotNull(s.RemoveEntry(ClientKind.OpenCode));

        var json = JsoncEditor.Parse(File.ReadAllText(s.OpenCodeConfig))!;
        Assert.Null(json["mcp"]!["outlook"]);
        Assert.Null(json["mcp"]!["servers"]!["outlook"]);
        Assert.NotNull(json["mcp"]!["servers"]!["other"]);
        var state = s.Detect(ClientKind.OpenCode);
        Assert.False(state.IsConfigured);
        Assert.Null(state.Warning);
    }

    [Fact]
    public void Opencode_servers_block_alone_is_not_flagged()
    {
        var s = Setup();
        Put(s.OpenCodeConfig, """{ "mcp": { "servers": { "other": { "type": "local" } } } }""");
        var state = s.Detect(ClientKind.OpenCode);
        Assert.False(state.IsConfigured);
        Assert.Null(state.Warning);
        Assert.Null(state.Problem);
    }

    [Fact]
    public void Opencode_moved_folder_is_detected_and_written_again()
    {
        Setup(Path.Join(_root, "Old zip", "OutlookMcp.exe")).WriteOpenCode();
        var s = Setup();
        Assert.True(s.Detect(ClientKind.OpenCode).PointsElsewhere(s.ExePath));
        s.WriteOpenCode();
        Assert.False(s.Detect(ClientKind.OpenCode).PointsElsewhere(s.ExePath));
    }

    [Fact]
    public void Wsl_path_conversion()
    {
        Assert.Equal("/mnt/c/Users/max.muster/AppData/Local/OutlookMcp/current/OutlookMcp.exe",
            ClientSetupService.ToWslPath(@"C:\Users\max.muster\AppData\Local\OutlookMcp\current\OutlookMcp.exe"));
        Assert.Equal("/mnt/d/tools/OutlookMcp.exe", ClientSetupService.ToWslPath(@"D:\tools\OutlookMcp.exe"));
        Assert.Equal("relative/OutlookMcp.exe", ClientSetupService.ToWslPath(@"relative\OutlookMcp.exe"));
    }

    [Fact]
    public void Wsl_entry_uses_mnt_path()
    {
        var s = Setup(@"C:\Users\max.muster\AppData\Local\OutlookMcp\current\OutlookMcp.exe");
        var entry = s.OpenCodeWslEntry();
        Assert.Equal("/mnt/c/Users/max.muster/AppData/Local/OutlookMcp/current/OutlookMcp.exe", Assert.Single(entry["command"]!.AsArray())!.GetValue<string>());
        Assert.True(entry["enabled"]!.GetValue<bool>());
    }

    [Fact]
    public void Entry_of_another_program_with_the_same_name_is_left_alone()
    {
        var s = Setup();
        const string text = """{ "mcpServers": { "outlook": { "command": "someone-elses.exe" } } }""";
        Put(s.ClaudeDesktopConfig, text);
        Assert.False(s.Detect(ClientKind.ClaudeDesktop).IsConfigured);
        Assert.Null(s.RemoveEntry(ClientKind.ClaudeDesktop));
        Assert.Equal(text, File.ReadAllText(s.ClaudeDesktopConfig));
    }

    [Fact]
    public void Vscode_workspace_file_gets_the_entry()
    {
        var s = Setup();
        var result = s.WriteVsCode(Path.Join(_root, "work"));
        Assert.Equal(Path.Join(_root, "work", ".vscode", "mcp.json"), result.Path);
        Assert.Contains("\"outlook\"", File.ReadAllText(result.Path), StringComparison.Ordinal);
        Assert.False(File.Exists(s.VsCodeUserConfig));
    }

    [Fact]
    public void Snippets_are_the_entries_the_page_shows()
    {
        var s = Setup(@"C:\Users\max.müller\OutlookMcp.exe");
        const string exe = @"C:\\Users\\max.müller\\OutlookMcp.exe";
        Assert.Equal($$"""
            "outlook": { "command": "{{exe}}", "args": [] }
            """, s.Snippet(ClientKind.ClaudeDesktop));
        Assert.Equal($$"""
            "outlook": { "type": "stdio", "command": "{{exe}}", "args": [] }
            """, s.Snippet(ClientKind.VsCode));
        Assert.Equal($$"""
            "outlook": { "type": "local", "command": ["{{exe}}"], "enabled": true }
            """, s.Snippet(ClientKind.OpenCode));
        Assert.Equal("""
            "outlook": { "type": "local", "command": ["/mnt/c/Users/max.müller/OutlookMcp.exe"], "enabled": true }
            """, s.Snippet(ClientKind.OpenCodeWsl));
    }

    [Fact]
    public void Written_files_contain_no_secret()
    {
        var s = Setup();
        string[] paths = [s.WriteClaudeDesktop().Path, s.WriteCopilotCli().Path, s.WriteVsCode().Path, s.WriteOpenCode().Path];
        foreach (var text in paths.Select(File.ReadAllText))
        {
            Assert.DoesNotContain("@", text, StringComparison.Ordinal);
            Assert.DoesNotContain("http", text, StringComparison.Ordinal);
            Assert.DoesNotContain("env", text, StringComparison.Ordinal);
        }
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
