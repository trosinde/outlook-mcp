using System.Diagnostics;
using System.Text.Json.Nodes;
using OutlookMcp.Core;

namespace OutlookMcp.IntegrationTests;

[Trait("Category", "Process")]
[Collection(ProcessTests.Name)]
public sealed class BridgeProcessTests : IDisposable
{
    private readonly AppUnderTest _app = new();

    [Fact]
    public async Task Bridge_starts_the_manager_and_answers_initialize_and_tools_list()
    {
        var ct = TestContext.Current.CancellationToken;
        Assert.Empty(AppUnderTest.RunningManagers());
        using var client = new McpClientProcess(_app);

        var init = await client.InitializeAsync(ct);
        var tools = await client.RequestAsync("tools/list", null, ct);

        Assert.Equal(ProductInfo.McpServerName, init["result"]?["serverInfo"]?["name"]?.GetValue<string>());
        Assert.True(init["result"]?["capabilities"]?["tools"]?["listChanged"]?.GetValue<bool>());
        Assert.Empty(tools["result"]?["tools"]?.AsArray() ?? throw new InvalidOperationException(tools.ToJsonString()));
        Assert.Single(AppUnderTest.RunningManagers());
    }

    [Fact]
    public async Task Two_clients_at_the_same_time_share_one_manager()
    {
        var ct = TestContext.Current.CancellationToken;
        using var first = new McpClientProcess(_app);
        using var second = new McpClientProcess(_app);

        var answers = await Task.WhenAll(first.InitializeAsync(ct), second.InitializeAsync(ct));
        var lists = await Task.WhenAll(first.RequestAsync("tools/list", null, ct), second.RequestAsync("tools/list", null, ct));

        Assert.All(answers, a => Assert.NotNull(a["result"]));
        Assert.All(lists, l => Assert.NotNull(l["result"]?["tools"]));
        Assert.Equal(1, await AppUnderTest.SettledManagerCountAsync(ct));
    }

    [Fact]
    public async Task Closing_stdin_ends_the_bridge_and_leaves_the_manager_running()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        client.CloseInput();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await client.Process.WaitForExitAsync(timeout.Token);

        Assert.Equal(0, client.Process.ExitCode);
        Assert.Single(AppUnderTest.RunningManagers());
    }

    [Fact]
    public async Task Unknown_method_returns_a_json_rpc_error_instead_of_hanging()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var answer = await client.RequestAsync("does/not/exist", new JsonObject(), ct);

        Assert.NotNull(answer["error"]);
    }

    [Fact]
    public async Task Second_manager_start_exits_and_keeps_the_first()
    {
        var ct = TestContext.Current.CancellationToken;
        using var first = Process.Start(_app.StartInfo(AppUnderTest.ManagerPath, ProductInfo.AutostartSwitch))!;
        await WaitForPipeAsync(ct);

        using var second = Process.Start(_app.StartInfo(AppUnderTest.ManagerPath))!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await second.WaitForExitAsync(timeout.Token);

        Assert.Equal(0, second.ExitCode);
        Assert.False(first.HasExited);
    }

    private async Task WaitForPipeAsync(CancellationToken ct)
    {
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);
    }

    public void Dispose() => _app.Dispose();
}
