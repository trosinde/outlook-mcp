using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace OutlookMcp.IntegrationTests;

/// <summary>Starts the real OutlookMcp.exe like an MCP client does. No Outlook needed.</summary>
[Trait("Category", "Process")]
public class StdioServerTests
{
    public static TheoryData<string> ProtocolVersions => ["2024-11-05", "2025-06-18", "2025-11-25"];

    [Theory]
    [MemberData(nameof(ProtocolVersions))]
    public async Task Handshake_Ping_ToolsList(string protocolVersion)
    {
        var ct = TestContext.Current.CancellationToken;
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "outlook",
            Command = ServerProcess.ExePath,
            Arguments = ["--stdio"],
            EnvironmentVariables = ServerProcess.Environment_,
        });

        await using var client = await McpClient.CreateAsync(
            transport,
            new McpClientOptions { ClientInfo = new Implementation { Name = "integration-test", Version = "1" }, ProtocolVersion = protocolVersion },
            cancellationToken: ct);

        client.NegotiatedProtocolVersion.ShouldBe(protocolVersion);
        client.ServerInfo.ShouldNotBeNull().Name.ShouldBe("outlook");
        await client.PingAsync(cancellationToken: ct);
        (await client.ListToolsAsync(cancellationToken: ct)).ShouldBeEmpty();
    }

    /// <summary>2026-07-28 is what current Claude Code speaks: no initialize, no ping.</summary>
    [Fact]
    public async Task ToolsList_HandshakeFreeProtocol()
    {
        var ct = TestContext.Current.CancellationToken;
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "outlook",
            Command = ServerProcess.ExePath,
            Arguments = ["--stdio"],
            EnvironmentVariables = ServerProcess.Environment_,
        });

        await using var client = await McpClient.CreateAsync(
            transport,
            new McpClientOptions { ClientInfo = new Implementation { Name = "integration-test", Version = "1" }, ProtocolVersion = "2026-07-28" },
            cancellationToken: ct);

        client.NegotiatedProtocolVersion.ShouldBe("2026-07-28");
        (await client.ListToolsAsync(cancellationToken: ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Stdout_ContainsOnlyJsonRpc_AndProcessExitsWhenStdinCloses()
    {
        var ct = TestContext.Current.CancellationToken;
        using var process = Start("--stdio");

        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"raw","version":"1"}}}""");
        await process.StandardInput.FlushAsync(ct);
        var first = await process.StandardOutput.ReadLineAsync(ct);
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":2,"method":"ping"}""");
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":3,"method":"tools/list"}""");
        await process.StandardInput.FlushAsync(ct);
        var lines = new List<string> { first! };
        lines.Add((await process.StandardOutput.ReadLineAsync(ct))!);
        lines.Add((await process.StandardOutput.ReadLineAsync(ct))!);

        // Client closes stdin: the process must end on its own and write nothing more.
        process.StandardInput.Close();
        var rest = await process.StandardOutput.ReadToEndAsync(ct);
        using var exit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        exit.CancelAfter(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(exit.Token);

        process.ExitCode.ShouldBe(0);
        rest.ShouldBeEmpty();
        foreach (var line in lines)
        {
            using var doc = JsonDocument.Parse(line);
            doc.RootElement.GetProperty("jsonrpc").GetString().ShouldBe("2.0");
        }

        lines.Select(l => JsonDocument.Parse(l).RootElement.GetProperty("id").GetInt32()).Order().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task Version_PrintsVersionOnly()
    {
        using var process = Start("--version");
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        process.ExitCode.ShouldBe(0);
        output.Trim().ShouldMatch(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$");
    }

    [Theory]
    [InlineData("")]
    [InlineData("--http")]
    public async Task InvalidArguments_ExitWithCode2AndNoStdout(string argument)
    {
        using var process = Start(argument);
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        process.ExitCode.ShouldBe(2);
        output.ShouldBeEmpty();
    }

    private static Process Start(string arguments)
    {
        var info = new ProcessStartInfo(ServerProcess.ExePath, arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var (key, value) in ServerProcess.Environment_)
        {
            info.Environment[key] = value;
        }

        return Process.Start(info) ?? throw new InvalidOperationException("Process did not start.");
    }
}
