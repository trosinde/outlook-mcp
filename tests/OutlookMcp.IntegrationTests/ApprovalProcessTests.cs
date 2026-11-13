using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using OutlookMcp.Core;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.IntegrationTests;

/// <summary>
/// Acceptance criteria of spec section 9 through bridge and manager. The approval answer comes from the
/// test hook OUTLOOKMCP_TEST_APPROVAL, which only works for test instances and can never approve.
/// </summary>
[Trait("Category", "Process")]
[Collection(ProcessTests.Name)]
public sealed class ApprovalProcessTests : IDisposable
{
    private readonly AppUnderTest _app = new();

    private static JsonObject SendArguments() => new()
    {
        ["to"] = new JsonArray("kunde@example.com"),
        ["subject"] = "Prozesstest",
        ["body"] = "Geheimer Inhalt",
    };

    [Fact]
    public async Task Rejected_send_returns_denied_by_user_sends_nothing_and_is_audited()
    {
        var ct = TestContext.Current.CancellationToken;
        _app.Environment["OUTLOOKMCP_TEST_APPROVAL"] = "deny";
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var (result, payload) = await client.CallToolAsync("outlook_mail_send", SendArguments(), ct);
        var (_, sent) = await client.CallToolAsync("outlook_mail_list", new JsonObject { ["folder"] = "sent" }, ct);

        Assert.True(result["isError"]?.GetValue<bool>());
        Assert.Equal(ErrorCodes.DeniedByUser, payload["error"]?["code"]?.GetValue<string>());
        Assert.Equal(["Antwort"], sent["items"]!.AsArray().Select(i => i!["subject"]!.GetValue<string>()));

        var rows = AuditRows();
        Assert.Contains(rows, r => r is { Tool: "outlook_mail_send", Approval: "DeniedByUser", Result: ErrorCodes.DeniedByUser, Client: "integration-test" });
        Assert.DoesNotContain(rows, r => r.Parameters.Contains("Geheimer Inhalt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Unanswered_send_expires_as_denied_by_user()
    {
        var ct = TestContext.Current.CancellationToken;
        _app.WriteSettings("""{ "schema_version": 1, "approval_timeout_seconds": 10 }""");
        _app.Environment["OUTLOOKMCP_TEST_APPROVAL"] = "timeout";
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var watch = Stopwatch.StartNew();
        var (_, payload) = await client.CallToolAsync("outlook_mail_send", SendArguments(), ct);

        Assert.Equal(ErrorCodes.DeniedByUser, payload["error"]?["code"]?.GetValue<string>());
        Assert.Contains("10 s", payload["error"]?["message"]?.GetValue<string>(), StringComparison.Ordinal);
        Assert.InRange(watch.Elapsed, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(30));
        Assert.Contains(AuditRows(), r => r is { Tool: "outlook_mail_send", Approval: "TimedOut" });
    }

    [Fact]
    public async Task Read_only_hides_every_changing_tool_from_the_client()
    {
        var ct = TestContext.Current.CancellationToken;
        _app.WriteSettings("""{ "schema_version": 1, "read_only": true }""");
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var tools = await client.RequestAsync("tools/list", null, ct);

        var names = tools["result"]!["tools"]!.AsArray().Select(t => t!["name"]!.GetValue<string>()).Order().ToList();
        Assert.Equal(ToolCatalog.ReadToolNames.Order(), names);
    }

    [Fact]
    public async Task Broken_settings_do_not_stop_the_manager()
    {
        var ct = TestContext.Current.CancellationToken;
        _app.WriteSettings("{ not json");
        using var client = new McpClientProcess(_app);

        var init = await client.InitializeAsync(ct);

        Assert.NotNull(init["result"]);
        Assert.Single(Directory.GetFiles(_app.Paths.SettingsDirectory, "settings.json.broken-*"));
    }

    private List<(string Tool, string Approval, string Result, string Client, string Parameters)> AuditRows()
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = _app.Paths.AuditDatabase, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT tool, approval, result, client, parameters FROM calls";
        using var reader = command.ExecuteReader();
        var rows = new List<(string, string, string, string, string)>();
        while (reader.Read())
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }

        return rows;
    }

    public void Dispose() => _app.Dispose();
}
