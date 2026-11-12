using System.IO.Pipes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core;
using OutlookMcp.Core.Hosting;

namespace OutlookMcp.Tests;

/// <summary>Talks to the real MCP server over in-memory pipes, the same way a client does through the bridge.</summary>
public sealed class McpSessionTests : IAsyncDisposable
{
    private readonly AnonymousPipeServerStream _clientToServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream _serverToClient = new(PipeDirection.Out);
    private readonly AnonymousPipeClientStream _serverInput;
    private readonly AnonymousPipeClientStream _clientInput;
    private readonly CancellationTokenSource _stop = new();
    private readonly ToolRegistry _registry = new();
    private Task? _server;

    public McpSessionTests()
    {
        _serverInput = new AnonymousPipeClientStream(PipeDirection.In, _clientToServer.ClientSafePipeHandle);
        _clientInput = new AnonymousPipeClientStream(PipeDirection.In, _serverToClient.ClientSafePipeHandle);
    }

    private async Task<McpClient> ConnectAsync()
    {
        _server = new McpSession(_registry).RunAsync(_serverInput, _serverToClient, _stop.Token);
        var transport = new StreamClientTransport(_clientToServer, _clientInput);
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Server_introduces_itself_as_outlook_and_announces_tool_list_changes()
    {
        await using var client = await ConnectAsync();

        var info = Assert.IsType<Implementation>(client.ServerInfo);
        Assert.Equal(ProductInfo.McpServerName, info.Name);
        Assert.Equal(McpSession.ServerVersion, info.Version);
        Assert.True(client.ServerCapabilities.Tools?.ListChanged);
    }

    [Fact]
    public async Task Empty_server_lists_no_tools()
    {
        await using var client = await ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(tools);
    }

    [Fact]
    public async Task Tools_added_to_the_registry_are_visible_to_connected_clients()
    {
        await using var client = await ConnectAsync();

        _registry.Tools.Add(McpServerTool.Create(() => "pong", new McpServerToolCreateOptions { Name = "test_ping" }));
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("test_ping", Assert.Single(tools).Name);
    }

    [Fact]
    public void Options_carry_the_shared_tool_collection()
    {
        var options = new McpSession(_registry).CreateOptions();

        Assert.Same(_registry.Tools, options.ToolCollection);
        Assert.Equal(ProductInfo.McpServerName, options.ServerInfo?.Name);
    }

    [Fact]
    public async Task Run_rejects_missing_streams()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => new McpSession(_registry).RunAsync(null!, Stream.Null, TestContext.Current.CancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _clientToServer.DisposeAsync();
        await _serverToClient.DisposeAsync();
        if (_server is not null)
        {
            try
            {
                await _server;
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
        }

        await _serverInput.DisposeAsync();
        await _clientInput.DisposeAsync();
        _stop.Dispose();
    }
}
