using OutlookMcp.Core;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Tests;

/// <summary>Acceptance criteria of spec section 9 around approvals and read-only, against the real gate.</summary>
public sealed class GateTests : IAsyncDisposable
{
    private readonly ToolHarness _h = new();

    private static Dictionary<string, object?> Mail(string subject = "Angebot") => new()
    {
        ["to"] = new[] { "kunde@example.com" },
        ["cc"] = new[] { "chef@example.com" },
        ["subject"] = subject,
        ["body"] = "Guten Tag, **anbei** das Angebot.",
    };

    [Fact]
    public async Task Send_asks_and_runs_after_approval()
    {
        var json = await _h.OkAsync("outlook_mail_send", Mail());

        Assert.True(json.GetProperty("sent").GetBoolean());
        Assert.Equal(["mail:Angebot"], _h.World.Outbox);
        var request = Assert.Single(_h.Approvals.Requests);
        Assert.Equal("outlook_mail_send", request.Tool);
        Assert.Equal(ToolHarness.ClientName, request.Client);
        Assert.Equal("Postfach Test", request.Account);
        Assert.Equal(["kunde@example.com"], request.To);
        Assert.Equal(["chef@example.com"], request.Cc);
        Assert.Equal("Angebot", request.Subject);
        Assert.StartsWith("Guten Tag", request.TextStart, StringComparison.Ordinal);
        Assert.Equal(ToolHarness.Now + TimeSpan.FromSeconds(120), request.ExpiresAt);
        Assert.Equal(ApprovalSource.User, _h.Audit.Entries.Single().Approval);
    }

    [Fact]
    public async Task Long_text_is_shortened_in_the_dialog_and_kept_whole_for_view_in_window()
    {
        var body = string.Concat(Enumerable.Repeat("Zeile mit Text. ", 40));
        var args = Mail();
        args["body"] = body;

        await _h.OkAsync("outlook_mail_send", args);

        var request = Assert.Single(_h.Approvals.Requests);
        Assert.EndsWith(" …", request.TextStart, StringComparison.Ordinal);
        Assert.True(request.TextStart!.Length < body.Length);
        Assert.Equal(body.Trim(), request.FullText?.Trim());
    }

    [Fact]
    public async Task Rejected_send_is_denied_by_user_and_nothing_is_sent()
    {
        _h.Approvals.Answer = ApprovalAnswer.Denied;

        Assert.Equal(ErrorCodes.DeniedByUser, await _h.ErrorCodeAsync("outlook_mail_send", Mail()));
        Assert.Empty(_h.World.Outbox);
        Assert.Equal(ApprovalSource.DeniedByUser, _h.Audit.Entries.Single().Approval);
        Assert.Equal(ErrorCodes.DeniedByUser, _h.Audit.Entries.Single().Result);
    }

    [Fact]
    public async Task Expired_approval_is_denied_by_user_and_nothing_is_sent()
    {
        _h.Approvals.Answer = ApprovalAnswer.TimedOut;

        var (json, isError) = await _h.CallAsync("outlook_mail_send", Mail());

        Assert.True(isError);
        Assert.Equal(ErrorCodes.DeniedByUser, json.GetProperty("error").GetProperty("code").GetString());
        Assert.Contains("120 s", json.GetProperty("error").GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Empty(_h.World.Outbox);
        Assert.Equal(ApprovalSource.TimedOut, _h.Audit.Entries.Single().Approval);
    }

    [Fact]
    public async Task Session_exception_skips_later_approvals_for_that_tool_only()
    {
        _h.Approvals.Answer = ApprovalAnswer.ApprovedForSession;
        await _h.OkAsync("outlook_mail_send", Mail("eins"));

        await _h.OkAsync("outlook_mail_send", Mail("zwei"));
        var deleteId = _h.World.Accounts[0].Mails[0].Id;
        await _h.OkAsync("outlook_mail_delete", new() { ["id"] = deleteId });

        Assert.Equal(["outlook_mail_send", "outlook_mail_delete"], _h.Approvals.Requests.Select(r => r.Tool));
        Assert.Equal([ApprovalSource.User, ApprovalSource.Session, ApprovalSource.User], _h.Audit.Entries.Select(e => e.Approval));
    }

    [Fact]
    public async Task Allowed_tools_run_without_asking()
    {
        var id = _h.World.Accounts[0].Mails[0].Id;

        await _h.OkAsync("outlook_mail_create_draft", new() { ["to"] = new[] { "a@example.com" }, ["subject"] = "Entwurf", ["body"] = "x" });
        await _h.OkAsync("outlook_mail_set_category", new() { ["id"] = id, ["add"] = new[] { "Intern" } });
        await _h.OkAsync("outlook_mail_list");

        Assert.Empty(_h.Approvals.Requests);
        Assert.All(_h.Audit.Entries, e => Assert.Equal(ApprovalSource.Policy, e.Approval));
        Assert.Equal(3, _h.Audit.Entries.Count);
    }

    [Fact]
    public async Task Read_only_hides_every_changing_tool_from_the_client()
    {
        var client = await _h.ConnectAsync();

        _h.Settings.ReadOnly = true;
        _h.Republish();
        var tools = (await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(t => t.Name).ToList();

        Assert.Equal(ToolCatalog.ReadToolNames.Order(), tools.Order());
    }

    [Fact]
    public async Task Blocked_tool_is_not_offered_and_the_gate_refuses_it()
    {
        var client = await _h.ConnectAsync();
        _h.Settings.Rights.Tools["outlook_mail_delete"] = RightLevel.Blocked;
        _h.Republish();

        var tools = (await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(t => t.Name).ToList();
        var direct = await _h.Gate.RunAsync("outlook_mail_delete", null, "x", _ => throw new InvalidOperationException("must not run"), TestContext.Current.CancellationToken);

        Assert.DoesNotContain("outlook_mail_delete", tools);
        Assert.Equal(23, tools.Count);
        Assert.True(direct.IsError);
        Assert.Equal(ApprovalSource.DeniedByPolicy, _h.Audit.Entries.Single().Approval);
    }

    [Fact]
    public async Task Audit_never_contains_the_body_and_counts_recipients()
    {
        await _h.OkAsync("outlook_mail_send", Mail());

        var entry = _h.Audit.Entries.Single();
        Assert.DoesNotContain("Guten Tag", entry.Parameters, StringComparison.Ordinal);
        Assert.DoesNotContain("kunde@example.com", entry.Parameters, StringComparison.Ordinal);
        Assert.Contains("\"to\":1", entry.Parameters, StringComparison.Ordinal);
        Assert.Contains("\"subject\":\"Angebot\"", entry.Parameters, StringComparison.Ordinal);
        Assert.Equal("ok", entry.Result);
        Assert.Equal(ToolHarness.ClientName, entry.Client);
    }

    [Fact]
    public async Task Broken_audit_does_not_break_the_call()
    {
        _h.Audit.Fail = true;

        await _h.OkAsync("outlook_mail_list");
    }

    [Fact]
    public async Task Unknown_item_fails_before_asking()
    {
        Assert.Equal(ErrorCodes.NotFound, await _h.ErrorCodeAsync("outlook_mail_delete", new() { ["id"] = "nope" }));
        Assert.Empty(_h.Approvals.Requests);
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();
}
