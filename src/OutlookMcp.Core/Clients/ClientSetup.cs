using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OutlookMcp.Core.Clients;

public enum ClientKind
{
    ClaudeCode,
    ClaudeDesktop,
    CopilotCli,
    VsCode,
    OpenCode,

    /// <summary>OpenCode running in WSL: entry and prompt to copy; its file cannot be read or written from Windows.</summary>
    OpenCodeWsl,
}

/// <summary>OpenCode 1.x keeps servers directly under "mcp", 2.x under "mcp" → "servers".</summary>
public enum OpenCodeFormat
{
    V1,
    V2,
}

/// <summary>What the page shows per client.</summary>
/// <param name="IsConfigured">There is an entry "outlook" that starts OutlookMcp.exe.</param>
/// <param name="ConfiguredCommand">Program the existing entry starts; null when there is none.</param>
/// <param name="Problem">Why the file could not be read; the file is then left alone.</param>
/// <param name="Warning">The entry needs attention (OpenCode: on both levels).</param>
/// <param name="Detail">Detected format of the OpenCode file.</param>
public sealed record ClientState(
    ClientKind Kind,
    string Name,
    bool IsConfigured,
    string? ConfigPath,
    string? ConfiguredCommand = null,
    string? Problem = null,
    string? Warning = null,
    string? Detail = null)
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
/// Registers OutlookMcp.exe in MCP clients (spec client-setup). Changes only the entry "outlook", keeps everything
/// else, backs the file up first, refuses invalid JSON and never writes account data. Same rules as the other MCP servers.
/// </summary>
public sealed class ClientSetupService(ClientEnvironment env, TimeProvider? time = null)
{
    public const string ServerName = ProductInfo.McpServerName;

    public const string OpenCodeWslConfig = "~/.config/opencode/opencode.json";

    public const string OpenCodeDuplicateWarning = "“outlook” is under “mcp” and under “mcp” → “servers” – keep one";

    public const string CopilotCliMissing = "Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.";

    /// <summary>Question to check the setup after restarting the client.</summary>
    public const string TestQuestion = "Test question after the restart: “Which unread mails from today need an answer from me?”";

    private const string FileRules =
        "Make a backup copy of the file first, change nothing else (no tokens, headers or other servers either) and keep the JSON valid.";

    /// <summary>Part of every path to the bridge; an entry "outlook" of another program is not ours.</summary>
    private const string ProgramMarker = "OutlookMcp";

    private static readonly JsonSerializerOptions EntryOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] CliExtensions = [".exe", ".cmd", ".bat"];

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string DisplayName(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Claude Code",
        ClientKind.ClaudeDesktop => "Claude Desktop",
        ClientKind.CopilotCli => "GitHub Copilot CLI",
        ClientKind.VsCode => "VS Code / Copilot",
        ClientKind.OpenCode => "OpenCode",
        _ => "OpenCode (WSL)",
    };

    /// <summary>
    /// Client names an MCP client reports in its handshake, matched case-insensitively. OpenCode reports the same name
    /// on Windows and in WSL, so it always counts as <see cref="ClientKind.OpenCode"/>.
    /// </summary>
    public static bool Matches(ClientKind kind, string clientName)
    {
        ArgumentNullException.ThrowIfNull(clientName);
        var n = clientName.ToUpperInvariant();
        var isVsCode = n.Contains("VISUAL STUDIO CODE", StringComparison.Ordinal) || n.Contains("VSCODE", StringComparison.Ordinal);
        return kind switch
        {
            ClientKind.ClaudeCode => n.Contains("CLAUDE-CODE", StringComparison.Ordinal) || n.Contains("CLAUDE CODE", StringComparison.Ordinal),
            ClientKind.ClaudeDesktop => n.Contains("CLAUDE-AI", StringComparison.Ordinal) || n.Contains("CLAUDE DESKTOP", StringComparison.Ordinal),
            ClientKind.VsCode => isVsCode,
            ClientKind.CopilotCli => !isVsCode && n.Contains("COPILOT", StringComparison.Ordinal),
            ClientKind.OpenCode => n.Contains("OPENCODE", StringComparison.Ordinal),
            _ => false,
        };
    }

    public string ExePath => env.BridgeExePath;

    /// <summary>The same program seen from WSL: C:\Users\… becomes /mnt/c/Users/….</summary>
    public string WslExePath => ToWslPath(ExePath);

    public static string ToWslPath(string windowsPath)
    {
        ArgumentNullException.ThrowIfNull(windowsPath);
        if (windowsPath.Length >= 3 && char.IsAsciiLetter(windowsPath[0]) && windowsPath[1] == ':' && windowsPath[2] is '\\' or '/')
        {
            return "/mnt/" + char.ToLowerInvariant(windowsPath[0]) + windowsPath[2..].Replace('\\', '/');
        }

        return windowsPath.Replace('\\', '/');
    }

    public string ClaudeDesktopConfig => Path.Combine(env.AppData, "Claude", "claude_desktop_config.json");

    public string VsCodeUserConfig => Path.Combine(env.AppData, "Code", "User", "mcp.json");

    public string ClaudeCodeConfig => Path.Combine(env.UserProfile, ".claude.json");

    public string CopilotCliConfig => Path.Join(env.UserProfile, ".copilot", "mcp-config.json");

    /// <summary>opencode.json when only that exists, otherwise opencode.jsonc.</summary>
    public string OpenCodeConfig
    {
        get
        {
            var dir = Path.Join(env.UserProfile, ".config", "opencode");
            var json = Path.Join(dir, "opencode.json");
            var jsonc = Path.Join(dir, "opencode.jsonc");
            return File.Exists(json) && !File.Exists(jsonc) ? json : jsonc;
        }
    }

    public static string VsCodeWorkspaceConfig(string folder) => Path.Join(folder, ".vscode", "mcp.json");

    /// <summary>Command for Claude Code (user scope), as in the manual.</summary>
    public string ClaudeCodeCommand => $"claude mcp add --scope user {ServerName} -- \"{ExePath}\"";

    /// <summary>Command for GitHub Copilot CLI (user configuration).</summary>
    public string CopilotCliCommand => $"copilot mcp add {ServerName} -- \"{ExePath}\"";

    /// <summary>Every client the Manager can see, in page order; OpenCode in WSL is not among them.</summary>
    public IReadOnlyList<ClientState> DetectAll() =>
        [Detect(ClientKind.ClaudeCode), Detect(ClientKind.ClaudeDesktop), Detect(ClientKind.CopilotCli), Detect(ClientKind.VsCode), Detect(ClientKind.OpenCode)];

    /// <summary>Reads the client's config. OpenCode in WSL cannot be read from here: never "configured".</summary>
    public ClientState Detect(ClientKind kind)
    {
        if (ConfigFile(kind) is not { } path)
        {
            return new(kind, DisplayName(kind), false, null);
        }

        if (!File.Exists(path))
        {
            return new(kind, DisplayName(kind), false, path);
        }

        try
        {
            var root = JsoncEditor.Parse(File.ReadAllText(path));
            if (kind == ClientKind.OpenCode)
            {
                return DetectOpenCode(root, path);
            }

            var entry = Find(root, EntryPaths(kind)[0]);
            return new(kind, DisplayName(kind), PointsToServer(entry), path, CommandOf(entry));
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new(kind, DisplayName(kind), false, path, Problem: ex.Message);
        }
    }

    private static ClientState DetectOpenCode(JsonNode? root, string path)
    {
        var format = OpenCodeFormatOf(root);
        var entries = EntryPaths(ClientKind.OpenCode).Select(p => Find(root, p)).Where(PointsToServer).ToList();

        // The entry on the level the Manager writes to decides whether the folder was moved.
        var current = Find(root, OpenCodeEntryPath(format)) is { } own && PointsToServer(own) ? own : entries.FirstOrDefault();
        return new(ClientKind.OpenCode, DisplayName(ClientKind.OpenCode), entries.Count > 0, path, CommandOf(current),
            Warning: entries.Count > 1 ? OpenCodeDuplicateWarning : null,
            Detail: format == OpenCodeFormat.V2 ? "format 2.x" : "format 1.x");
    }

    /// <summary>2.x when "mcp" holds an object "servers", otherwise 1.x (also for a missing file).</summary>
    public static OpenCodeFormat OpenCodeFormatOf(JsonNode? root) =>
        Find(root, ["mcp", "servers"]) is JsonObject ? OpenCodeFormat.V2 : OpenCodeFormat.V1;

    /// <summary>Format of the OpenCode config on disk; 1.x when the file is missing or not valid JSON.</summary>
    public OpenCodeFormat DetectOpenCodeFormat()
    {
        try
        {
            return File.Exists(OpenCodeConfig) ? OpenCodeFormatOf(JsoncEditor.Parse(File.ReadAllText(OpenCodeConfig))) : OpenCodeFormat.V1;
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException)
        {
            return OpenCodeFormat.V1;
        }
    }

    private static string[] OpenCodeEntryPath(OpenCodeFormat format) =>
        format == OpenCodeFormat.V2 ? ["mcp", "servers", ServerName] : ["mcp", ServerName];

    private string? ConfigFile(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => ClaudeCodeConfig,
        ClientKind.ClaudeDesktop => ClaudeDesktopConfig,
        ClientKind.CopilotCli => CopilotCliConfig,
        ClientKind.VsCode => VsCodeUserConfig,
        ClientKind.OpenCode => OpenCodeConfig,
        _ => null,
    };

    /// <summary>Where the entry can be in the client's file; only OpenCode has two places.</summary>
    private static IReadOnlyList<string[]> EntryPaths(ClientKind kind) => kind switch
    {
        ClientKind.VsCode => [["servers", ServerName]],
        ClientKind.OpenCode => [OpenCodeEntryPath(OpenCodeFormat.V1), OpenCodeEntryPath(OpenCodeFormat.V2)],
        _ => [["mcpServers", ServerName]],
    };

    private static JsonNode? Find(JsonNode? node, IEnumerable<string> path)
    {
        foreach (var key in path)
        {
            node = node is JsonObject obj && obj.TryGetPropertyValue(key, out var child) ? child : null;
        }

        return node;
    }

    private static bool PointsToServer(JsonNode? entry) =>
        entry is not null && entry.ToJsonString(EntryOptions).Contains(ProgramMarker, StringComparison.OrdinalIgnoreCase);

    /// <summary>The program an entry starts: "command" as text, or the first element of the list (OpenCode).</summary>
    private static string? CommandOf(JsonNode? entry)
    {
        var command = Find(entry, ["command"]);
        return (command is JsonArray { Count: > 0 } list ? list[0] : command) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    }

    public JsonObject ClaudeDesktopEntry() => new() { ["command"] = ExePath, ["args"] = new JsonArray() };

    public JsonObject CopilotCliEntry() => new() { ["type"] = "local", ["command"] = ExePath, ["args"] = new JsonArray(), ["tools"] = new JsonArray("*") };

    public JsonObject VsCodeEntry() => new() { ["type"] = "stdio", ["command"] = ExePath, ["args"] = new JsonArray() };

    public JsonObject OpenCodeEntry() => new() { ["type"] = "local", ["command"] = new JsonArray(ExePath), ["enabled"] = true };

    public JsonObject OpenCodeWslEntry() => new() { ["type"] = "local", ["command"] = new JsonArray(WslExePath), ["enabled"] = true };

    private static string Entry(JsonObject o) => $"\"{ServerName}\": {o.ToJsonString(EntryOptions)}";

    /// <summary>The entry with spaces, as the page shows it.</summary>
    private static string Spaced(JsonNode? node) => node switch
    {
        JsonObject o => $"{{ {string.Join(", ", o.Select(p => $"\"{p.Key}\": {Spaced(p.Value)}"))} }}",
        JsonArray a => $"[{string.Join(", ", a.Select(Spaced))}]",
        null => "null",
        _ => node.ToJsonString(EntryOptions),
    };

    /// <summary>Command or entry each side shows and copies.</summary>
    public string Snippet(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => ClaudeCodeCommand,
        ClientKind.CopilotCli => CopilotCliCommand,
        ClientKind.ClaudeDesktop => $"\"{ServerName}\": {Spaced(ClaudeDesktopEntry())}",
        ClientKind.VsCode => $"\"{ServerName}\": {Spaced(VsCodeEntry())}",
        ClientKind.OpenCode => $"\"{ServerName}\": {Spaced(OpenCodeEntry())}",
        _ => $"\"{ServerName}\": {Spaced(OpenCodeWslEntry())}",
    };

    /// <summary>
    /// Prompt to paste into an AI assistant that sets up the server itself. Built from the same entry the one-click
    /// write uses; contains no account name and no mail address.
    /// </summary>
    public string Prompt(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode =>
            $"Set up the MCP server “{ServerName}” for me: run {ClaudeCodeCommand}. If the entry already exists, " +
            $"remove it first with claude mcp remove --scope user {ServerName}. Then check with claude mcp list that “{ServerName}” is connected. " +
            "Do not add any account data or mail addresses – Outlook MCP Manager manages them.",
        ClientKind.ClaudeDesktop =>
            $"Edit the file {ClaudeDesktopConfig}: under “mcpServers”, add or replace the entry {Entry(ClaudeDesktopEntry())}. " +
            FileRules + " Then quit and restart Claude Desktop.",
        ClientKind.CopilotCli =>
            $"Set up the MCP server “{ServerName}” for me: run {CopilotCliCommand}. If an entry with this name already exists in " +
            $"~/.copilot/mcp-config.json, replace it. Then check with copilot mcp list that “{ServerName}” is listed. " +
            "Do not add any tokens, headers, account data or mail addresses – Outlook MCP Manager manages them.",
        ClientKind.VsCode =>
            $"Edit my VS Code user file {VsCodeUserConfig}: under “servers”, add or replace the entry {Entry(VsCodeEntry())}. " +
            FileRules + $" Then open “MCP: List Servers” in VS Code and start “{ServerName}”.",
        ClientKind.OpenCode => OpenCodePrompt(OpenCodeConfig, OpenCodeEntry()),
        _ => OpenCodePrompt(OpenCodeWslConfig + " in WSL", OpenCodeWslEntry()),
    };

    private static string OpenCodePrompt(string file, JsonObject entry) =>
        $"First run opencode --version. Then edit the file {file} (or opencode.jsonc next to it if that exists): with OpenCode 1.x the entry " +
        "belongs directly under “mcp”, with OpenCode 2.x under “mcp” → “servers”. " +
        $"Add or replace the entry {Entry(entry)} there. Do not move other servers between the two levels. " +
        FileRules + " Then restart OpenCode.";

    /// <summary>Where the setup prompt goes: the client itself, or an assistant that can edit the file.</summary>
    public static string PromptTarget(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Paste into Claude Code",
        ClientKind.ClaudeDesktop => "for an assistant with file access (e.g. Claude Code)",
        ClientKind.CopilotCli => "Paste into Copilot CLI",
        ClientKind.VsCode => "Paste into Copilot Chat in agent mode",
        _ => "Paste into OpenCode",
    };

    public ClientWriteResult WriteClaudeDesktop() => WriteEntry(ClaudeDesktopConfig, ["mcpServers", ServerName], ClaudeDesktopEntry());

    public ClientWriteResult WriteCopilotCli() => WriteEntry(CopilotCliConfig, ["mcpServers", ServerName], CopilotCliEntry());

    /// <summary>User mcp.json, or .vscode/mcp.json of a workspace folder.</summary>
    public ClientWriteResult WriteVsCode(string? workspaceFolder = null) =>
        WriteEntry(workspaceFolder is null ? VsCodeUserConfig : VsCodeWorkspaceConfig(workspaceFolder), ["servers", ServerName], VsCodeEntry());

    /// <summary>Writes on the level the existing file uses; other servers stay where they are.</summary>
    public ClientWriteResult WriteOpenCode() => WriteEntry(OpenCodeConfig, OpenCodeEntryPath(DetectOpenCodeFormat()), OpenCodeEntry());

    /// <summary>
    /// Removes the "outlook" entry wherever it starts OutlookMcp.exe (OpenCode: both levels); backs the file up first.
    /// Null when there was nothing to remove. Not for Claude Code: its command line owns the file.
    /// </summary>
    public ClientWriteResult? RemoveEntry(ClientKind kind)
    {
        if (ConfigFile(kind) is not { } path || !File.Exists(path))
        {
            return null;
        }

        var original = File.ReadAllText(path);
        var root = JsoncEditor.Parse(original);
        var updated = EntryPaths(kind)
            .Where(p => PointsToServer(Find(root, p)))
            .Aggregate(original, JsoncEditor.RemoveProperty);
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
    public static string? FindClaudeCli(string? pathVariable = null) => FindCli("claude", pathVariable);

    /// <summary>Finds the GitHub Copilot CLI on PATH (copilot.exe, copilot.cmd or copilot.bat).</summary>
    public static string? FindCopilotCli(string? pathVariable = null) => FindCli("copilot", pathVariable);

    private static string? FindCli(string command, string? pathVariable)
    {
        var path = pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(_ => CliExtensions, (dir, extension) => Path.Join(dir.Trim('"'), command + extension))
            .FirstOrDefault(File.Exists);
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
