using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Clients;
using OutlookMcp.Core.Configuration;

namespace OutlookMcp.Tests;

/// <summary>Core logic behind the main window (OpenSpec change add-main-window).</summary>
public sealed class ClientSetupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "clients-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTime _time = new();

    private string Exe => Path.Combine(_root, "Local", "OutlookMcp", "current", "OutlookMcp.exe");

    private ClientSetupService Setup(string? exe = null) =>
        new(new ClientEnvironment(Path.Combine(_root, "Roaming"), _root, exe ?? Exe), _time);

    [Fact]
    public void Write_keeps_other_entries_and_comments_and_backs_up()
    {
        var setup = Setup();
        Directory.CreateDirectory(Path.GetDirectoryName(setup.VsCodeUserConfig)!);
        File.WriteAllText(setup.VsCodeUserConfig, "{\n  // mine\n  \"servers\": {\n    \"other\": { \"type\": \"stdio\", \"command\": \"x\" }\n  }\n}\n");

        var result = setup.WriteVsCode();

        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
        var text = File.ReadAllText(setup.VsCodeUserConfig);
        Assert.Contains("// mine", text, StringComparison.Ordinal);
        Assert.Contains("\"other\"", text, StringComparison.Ordinal);
        var state = setup.Detect(ClientKind.VsCode);
        Assert.True(state.IsConfigured);
        Assert.Equal(Exe, state.ConfiguredCommand);

        Assert.NotNull(setup.RemoveEntry(ClientKind.VsCode));
        text = File.ReadAllText(setup.VsCodeUserConfig);
        Assert.Contains("\"other\"", text, StringComparison.Ordinal);
        Assert.False(setup.Detect(ClientKind.VsCode).IsConfigured);
        Assert.Null(setup.RemoveEntry(ClientKind.VsCode));
    }

    [Fact]
    public void Claude_desktop_from_scratch_has_no_backup()
    {
        var setup = Setup();
        var result = setup.WriteClaudeDesktop();
        Assert.Null(result.BackupPath);
        Assert.True(setup.Detect(ClientKind.ClaudeDesktop).IsConfigured);
        Assert.Contains("\"outlook\"", File.ReadAllText(setup.ClaudeDesktopConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_config_is_reported_and_not_changed()
    {
        var setup = Setup();
        Directory.CreateDirectory(Path.GetDirectoryName(setup.ClaudeDesktopConfig)!);
        File.WriteAllText(setup.ClaudeDesktopConfig, "{ \"mcpServers\": ");
        Assert.NotNull(setup.Detect(ClientKind.ClaudeDesktop).Problem);
        Assert.Throws<ClientConfigException>(() => setup.WriteClaudeDesktop());
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(setup.ClaudeDesktopConfig));
    }

    [Fact]
    public void Moved_folder_is_detected()
    {
        var old = Setup(Path.Combine(_root, "Old zip", "OutlookMcp.exe"));
        old.WriteClaudeDesktop();

        var state = Setup().Detect(ClientKind.ClaudeDesktop);

        Assert.True(state.PointsElsewhere(Exe));
        Assert.False(Setup().Detect(ClientKind.VsCode).PointsElsewhere(Exe));
        Setup().WriteClaudeDesktop();
        Assert.False(Setup().Detect(ClientKind.ClaudeDesktop).PointsElsewhere(Exe));
    }

    [Fact]
    public void Claude_code_entry_is_read_from_its_user_file()
    {
        var setup = Setup();
        Directory.CreateDirectory(_root);
        File.WriteAllText(setup.ClaudeCodeConfig, "{ \"mcpServers\": { \"outlook\": { \"type\": \"stdio\", \"command\": \"C:\\\\x\\\\OutlookMcp.exe\" } } }");
        var state = setup.Detect(ClientKind.ClaudeCode);
        Assert.True(state.IsConfigured);
        Assert.Equal(@"C:\x\OutlookMcp.exe", state.ConfiguredCommand);
    }

    [Fact]
    public void OpenCode_in_WSL_is_never_detected()
    {
        Assert.False(Setup().Detect(ClientKind.OpenCodeWsl).IsConfigured);
        Assert.Null(Setup().RemoveEntry(ClientKind.OpenCodeWsl));
        Assert.Equal(
            [ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.CopilotCli, ClientKind.VsCode, ClientKind.OpenCode],
            Setup().DetectAll().Select(s => s.Kind));
    }

    [Fact]
    public void Snippets_and_prompts_name_the_server_and_the_actual_exe()
    {
        var setup = Setup();
        foreach (var kind in Enum.GetValues<ClientKind>())
        {
            Assert.Contains("outlook", setup.Snippet(kind), StringComparison.Ordinal);
            Assert.Contains("outlook", setup.Prompt(kind), StringComparison.Ordinal);
            Assert.NotEmpty(ClientSetupService.PromptTarget(kind));
        }

        Assert.Equal($"claude mcp add --scope user outlook -- \"{Exe}\"", setup.ClaudeCodeCommand);
        Assert.Contains(setup.WslExePath, setup.Snippet(ClientKind.OpenCodeWsl), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"C:\Users\max\AppData\Local\OutlookMcp\current\OutlookMcp.exe", "/mnt/c/Users/max/AppData/Local/OutlookMcp/current/OutlookMcp.exe")]
    [InlineData(@"D:\tools\OutlookMcp.exe", "/mnt/d/tools/OutlookMcp.exe")]
    public void Wsl_path(string windows, string wsl) => Assert.Equal(wsl, ClientSetupService.ToWslPath(windows));

    [Theory]
    [InlineData(ClientKind.ClaudeCode, "claude-code")]
    [InlineData(ClientKind.OpenCode, "opencode")]
    [InlineData(ClientKind.CopilotCli, "github-copilot-cli")]
    [InlineData(ClientKind.ClaudeDesktop, "claude-ai")]
    [InlineData(ClientKind.VsCode, "Visual Studio Code")]
    public void Handshake_names_match_their_client(ClientKind kind, string name)
    {
        Assert.True(ClientSetupService.Matches(kind, name));
        Assert.Equal(1, Enum.GetValues<ClientKind>().Count(k => ClientSetupService.Matches(k, name)));
    }

    [Fact]
    public void Remove_from_jsonc_keeps_the_rest_valid()
    {
        const string text = "{\n  \"a\": 1,\n  \"b\": { \"c\": 2, \"d\": 3 }\n}";
        Assert.Equal("{\n  \"b\": { \"c\": 2, \"d\": 3 }\n}", JsoncEditor.RemoveProperty(text, ["a"]));
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": { \"c\": 2 }\n}", JsoncEditor.RemoveProperty(text, ["b", "d"]));
        Assert.Equal(text, JsoncEditor.RemoveProperty(text, ["x", "y"]));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}

public sealed class AuditQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus1", TimeSpan.FromHours(1), "Test", "Test");

    private static AuditEntry Entry(double hoursAgo, string tool = "outlook_mail_list", string result = "ok", ApprovalSource approval = ApprovalSource.Policy, string client = "claude-code", string parameters = "{}") =>
        new(Now.AddHours(-hoursAgo), client, tool, parameters, result, approval, 12);

    private static readonly AuditEntry[] Sample =
    [
        Entry(1),
        Entry(2, "outlook_mail_send", approval: ApprovalSource.DeniedByUser, result: "DENIED_BY_USER"),
        Entry(3, "outlook_calendar_list", result: "OUTLOOK_NOT_RUNNING"),
        Entry(20, "outlook_calendar_decline", client: "Vacation decline", parameters: "{\"mode\":\"automatic\"}"),
        Entry(30, result: "INVALID_ARGUMENT"),
    ];

    [Fact]
    public void Only_errors_lists_failed_calls_without_denials()
    {
        var errors = AuditQuery.Apply(Sample, new AuditFilter(Outcome: AuditOutcome.Errors)).ToList();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, e => Assert.NotEqual("ok", e.Result));
        Assert.Single(AuditQuery.Apply(Sample, new AuditFilter(Outcome: AuditOutcome.Denied)));
    }

    [Fact]
    public void Client_tool_text_and_period_filter()
    {
        Assert.Single(AuditQuery.Apply(Sample, new AuditFilter(Client: "Vacation decline")));
        Assert.Equal(2, AuditQuery.Apply(Sample, new AuditFilter(Tool: "OUTLOOK_MAIL_LIST")).Count());
        Assert.Single(AuditQuery.Apply(Sample, new AuditFilter(Text: "automatic")));
        Assert.Equal(3, AuditQuery.Apply(Sample, new AuditFilter(Since: Now.AddHours(-5))).Count());
    }

    [Fact]
    public void Figures_count_calls_since_local_midnight_and_errors_in_24_hours()
    {
        // Local now is 11:00 (UTC+1), so local midnight is 10 hours ago.
        var figures = AuditQuery.Figures(Sample, Now, Zone);
        Assert.Equal(3, figures.CallsToday);
        Assert.Equal(1, figures.Errors24Hours);
    }

    [Fact]
    public void Csv_quotes_fields_and_defuses_formulas()
    {
        var csv = AuditQuery.ToCsv([Entry(1, parameters: "=cmd|\"x\"")], Zone);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("time;client;tool;result;approval;duration_ms;parameters", lines[0]);
        Assert.Equal("\"2026-11-12 10:00:00\";\"claude-code\";\"outlook_mail_list\";\"ok\";\"Policy\";\"12\";\"'=cmd|\"\"x\"\"\"", lines[1]);
    }
}

public sealed class DefaultAccountTests : IAsyncDisposable
{
    private readonly ToolHarness _h = new();

    [Fact]
    public async Task Chosen_default_account_is_used_when_no_account_is_given()
    {
        _h.Settings = new AppSettings { DefaultAccount = "fake-archive" };
        var account = await _h.Environment.ResolveAccountAsync(null, calendar: false, CancellationToken.None);
        Assert.Equal("fake-archive", account.Id);
    }

    [Fact]
    public async Task Hidden_or_unknown_default_falls_back_to_the_outlook_default()
    {
        _h.Settings = new AppSettings { DefaultAccount = "fake-team" };
        Assert.Equal("fake-main", (await _h.Environment.ResolveAccountAsync(null, calendar: false, CancellationToken.None)).Id);
        _h.Settings = new AppSettings { DefaultAccount = "gone" };
        Assert.Equal("fake-main", (await _h.Environment.ResolveAccountAsync(null, calendar: false, CancellationToken.None)).Id);
    }

    [Fact]
    public async Task Connected_clients_are_listed_by_their_handshake_name()
    {
        Assert.Empty(_h.Session.ActiveClients);
        await _h.ConnectAsync();
        await WaitAsync(() => _h.Session.ActiveClients.Contains(ToolHarness.ClientName));
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    [Fact]
    public void Default_account_is_saved_as_default_account()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new AppSettings { DefaultAccount = "fake-main" }, SettingsStore.Json);
        Assert.Contains("\"default_account\": \"fake-main\"", json, StringComparison.Ordinal);
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();
}
