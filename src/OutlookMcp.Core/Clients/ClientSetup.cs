using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace OutlookMcp.Core.Clients;

public enum ClientKind
{
    ClaudeCode,
    ClaudeDesktop,
    VsCode,
    OpenCodeWsl,
}

/// <summary>What the page shows per client.</summary>
/// <param name="ConfiguredCommand">Program the existing entry starts; null when there is none.</param>
/// <param name="Problem">Why the file could not be read; the file is then left alone.</param>
public sealed record ClientState(ClientKind Kind, string Name, bool IsConfigured, string? ConfigPath, string? ConfiguredCommand = null, string? Problem = null)
{
    /// <summary>The entry starts an OutlookMcp.exe that is not the current one (folder moved, ui spec).</summary>
    public bool PointsElsewhere(string currentExe) =>
        IsConfigured && ConfiguredCommand is { Length: > 0 } command
        && !string.Equals(Path.GetFullPath(command), Path.GetFullPath(currentExe), StringComparison.OrdinalIgnoreCase);
}

public sealed record ClientWriteResult(string Path, string? BackupPath);

/// <summary>Folders of the signed-in user and the bridge to register.</summary>
public sealed record ClientEnvironment(string AppData, string UserProfile, string BridgeExePath);

/// <summary>
/// Registers OutlookMcp.exe in MCP clients (design D2 of add-main-window). Changes only the entry "outlook",
/// keeps everything else, backs the file up first and refuses invalid JSON. Same rules as the other MCP servers.
/// </summary>
public sealed class ClientSetupService(ClientEnvironment env, TimeProvider? time = null)
{
    public const string ServerName = ProductInfo.McpServerName;

    private const string FileRules =
        "Make a backup copy of the file first, change nothing else (no other servers either) and keep the JSON valid.";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string DisplayName(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Claude Code",
        ClientKind.ClaudeDesktop => "Claude Desktop",
        ClientKind.VsCode => "VS Code / Copilot",
        _ => "OpenCode (WSL)",
    };

    /// <summary>Client names an MCP client reports in its handshake, matched case-insensitively.</summary>
    public static bool Matches(ClientKind kind, string clientName)
    {
        ArgumentNullException.ThrowIfNull(clientName);
        var n = clientName.ToUpperInvariant();
        return kind switch
        {
            ClientKind.ClaudeCode => n.Contains("CLAUDE-CODE", StringComparison.Ordinal) || n.Contains("CLAUDE CODE", StringComparison.Ordinal),
            ClientKind.ClaudeDesktop => n.Contains("CLAUDE-AI", StringComparison.Ordinal) || n.Contains("CLAUDE DESKTOP", StringComparison.Ordinal),
            ClientKind.VsCode => n.Contains("VISUAL STUDIO CODE", StringComparison.Ordinal) || n.Contains("VSCODE", StringComparison.Ordinal) || n.Contains("COPILOT", StringComparison.Ordinal),
            _ => n.Contains("OPENCODE", StringComparison.Ordinal),
        };
    }

    public string ExePath => env.BridgeExePath;

    /// <summary>The same program seen from WSL: C:\Users\… becomes /mnt/c/Users/….</summary>
    public string WslExePath => ToWslPath(ExePath);

    public static string ToWslPath(string windowsPath)
    {
        ArgumentNullException.ThrowIfNull(windowsPath);
        if (windowsPath.Length >= 3 && windowsPath[1] == ':' && windowsPath[2] is '\\' or '/')
        {
            return "/mnt/" + char.ToLowerInvariant(windowsPath[0]) + windowsPath[2..].Replace('\\', '/');
        }

        return windowsPath.Replace('\\', '/');
    }

    public string ClaudeDesktopConfig => Path.Combine(env.AppData, "Claude", "claude_desktop_config.json");

    public string VsCodeUserConfig => Path.Combine(env.AppData, "Code", "User", "mcp.json");

    public string ClaudeCodeConfig => Path.Combine(env.UserProfile, ".claude.json");

    /// <summary>Command for Claude Code (user scope), as in the manual.</summary>
    public string ClaudeCodeCommand => $"claude mcp add --scope user {ServerName} -- \"{ExePath}\"";

    public IReadOnlyList<ClientState> DetectAll() =>
        [Detect(ClientKind.ClaudeCode), Detect(ClientKind.ClaudeDesktop), Detect(ClientKind.VsCode), Detect(ClientKind.OpenCodeWsl)];

    /// <summary>Reads the client's config. OpenCode lives inside WSL and cannot be read from here: never "configured".</summary>
    public ClientState Detect(ClientKind kind)
    {
        if (kind == ClientKind.OpenCodeWsl)
        {
            return new(kind, DisplayName(kind), false, null);
        }

        var (path, entryPath) = Entry(kind);
        if (!File.Exists(path))
        {
            return new(kind, DisplayName(kind), false, path);
        }

        try
        {
            var node = JsoncEditor.Parse(File.ReadAllText(path));
            foreach (var key in entryPath)
            {
                node = node is JsonObject obj && obj.TryGetPropertyValue(key, out var child) ? child : null;
            }

            var command = node is JsonObject entry && entry["command"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
            return new(kind, DisplayName(kind), node is not null, path, command);
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new(kind, DisplayName(kind), false, path, Problem: ex.Message);
        }
    }

    private (string Path, string[] EntryPath) Entry(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => (ClaudeCodeConfig, ["mcpServers", ServerName]),
        ClientKind.ClaudeDesktop => (ClaudeDesktopConfig, ["mcpServers", ServerName]),
        _ => (VsCodeUserConfig, ["servers", ServerName]),
    };

    public JsonObject ClaudeDesktopEntry() => new() { ["command"] = ExePath, ["args"] = new JsonArray() };

    public JsonObject VsCodeEntry() => new() { ["type"] = "stdio", ["command"] = ExePath, ["args"] = new JsonArray() };

    public JsonObject OpenCodeEntry() => new() { ["type"] = "local", ["command"] = new JsonArray(WslExePath), ["enabled"] = true };

    private static string Entry(JsonObject o) => $"\"{ServerName}\": {o.ToJsonString()}";

    /// <summary>Text for "Copy" on each card.</summary>
    public string Snippet(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => ClaudeCodeCommand,
        ClientKind.ClaudeDesktop => $"\"mcpServers\": {{ {Entry(ClaudeDesktopEntry())} }}",
        ClientKind.VsCode => $"\"servers\": {{ {Entry(VsCodeEntry())} }}",
        _ => $"\"mcp\": {{ {Entry(OpenCodeEntry())} }}",
    };

    /// <summary>Prompt to paste into an AI assistant that sets up the server itself. Built from the same entry the one-click write uses.</summary>
    public string Prompt(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode =>
            $"Set up the MCP server “{ServerName}” for me: run {ClaudeCodeCommand}. If the entry already exists, " +
            $"remove it first with claude mcp remove --scope user {ServerName}. Then check with claude mcp list that “{ServerName}” is connected. " +
            "Classic Outlook must be running.",
        ClientKind.ClaudeDesktop =>
            $"Edit the file {ClaudeDesktopConfig}: under “mcpServers”, add or replace the entry {Entry(ClaudeDesktopEntry())}. " +
            FileRules + " Then quit and restart Claude Desktop.",
        ClientKind.VsCode =>
            $"Edit my VS Code user file {VsCodeUserConfig}: under “servers”, add or replace the entry {Entry(VsCodeEntry())}. " +
            FileRules + $" Then open “MCP: List Servers” in VS Code and start “{ServerName}”.",
        _ =>
            $"Edit my OpenCode config ~/.config/opencode/opencode.json (or opencode.jsonc if that exists): the entry {Entry(OpenCodeEntry())} " +
            "must be directly under “mcp” – add or replace it. The command is the Windows program, called from WSL. " +
            FileRules + " Then restart OpenCode.",
    };

    /// <summary>Where the setup prompt goes: the client itself, or an assistant that can edit the file.</summary>
    public static string PromptTarget(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Paste into Claude Code",
        ClientKind.ClaudeDesktop => "Paste into Claude Code (Claude Desktop cannot edit its own config)",
        ClientKind.VsCode => "Paste into Copilot Chat in agent mode",
        _ => "Paste into OpenCode",
    };

    /// <summary>Example questions after setup ("Try it"); no real names.</summary>
    public static IReadOnlyList<string> TryIt { get; } =
    [
        "“Which unread mails from today need an answer from me?”",
        "“Find a free hour with Max Muster next week.”",
        "“Draft a short reply to the last mail from Max Muster.”",
    ];

    public ClientWriteResult WriteClaudeDesktop() => WriteEntry(ClaudeDesktopConfig, ["mcpServers", ServerName], ClaudeDesktopEntry());

    public ClientWriteResult WriteVsCode() => WriteEntry(VsCodeUserConfig, ["servers", ServerName], VsCodeEntry());

    /// <summary>Removes the "outlook" entry from Claude Desktop or VS Code; backs the file up first.</summary>
    public ClientWriteResult? RemoveEntry(ClientKind kind)
    {
        var (path, entryPath) = Entry(kind);
        if (!File.Exists(path))
        {
            return null;
        }

        var original = File.ReadAllText(path);
        var updated = JsoncEditor.RemoveProperty(original, entryPath);
        return string.Equals(updated, original, StringComparison.Ordinal) ? null : Replace(path, original, updated);
    }

    /// <summary>Adds or replaces the entry; backs up an existing file; refuses invalid JSON.</summary>
    public ClientWriteResult WriteEntry(string path, IReadOnlyList<string> entryPath, JsonNode entry)
    {
        var original = File.Exists(path) ? File.ReadAllText(path) : null;
        return Replace(path, original, JsoncEditor.SetProperty(original ?? "", entryPath, entry));
    }

    private ClientWriteResult Replace(string path, string? original, string updated)
    {
        string? backup = null;
        if (original is not null)
        {
            backup = $"{path}.outlook-mcp-backup-{_time.GetLocalNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";
            File.Copy(path, backup, overwrite: true);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".outlook-mcp-tmp";
        File.WriteAllText(tmp, updated);
        File.Move(tmp, path, overwrite: true);
        return new ClientWriteResult(path, backup);
    }

    /// <summary>Finds the claude CLI on PATH (claude.exe, claude.cmd or claude.bat).</summary>
    public static string? FindClaudeCli(string? pathVariable = null)
    {
        var path = pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in new[] { "claude.exe", "claude.cmd", "claude.bat" })
            {
                var candidate = Path.Combine(dir.Trim('"'), name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public Task<(bool Ok, string Output)> AddToClaudeCodeAsync(CancellationToken ct = default) =>
        RunClaudeAsync(["mcp", "add", "--scope", "user", ServerName, "--", ExePath], ct);

    public static Task<(bool Ok, string Output)> RemoveFromClaudeCodeAsync(CancellationToken ct = default) =>
        RunClaudeAsync(["mcp", "remove", "--scope", "user", ServerName], ct);

    private static async Task<(bool Ok, string Output)> RunClaudeAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var cli = FindClaudeCli();
        if (cli is null)
        {
            return (false, "Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.");
        }

        var psi = new ProcessStartInfo(cli)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("claude could not be started.");
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct).ConfigureAwait(false);
        var output = ((await stdout.ConfigureAwait(false)) + (await stderr.ConfigureAwait(false))).Trim();
        return (p.ExitCode == 0, output);
    }
}
