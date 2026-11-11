using System.IO.Pipes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OutlookMcp.Core.Mcp;
using Shouldly;

namespace OutlookMcp.Tests.Mcp;

/// <summary>Full MCP handshake against the Core configuration over in-memory pipes.</summary>
public class McpServerTests
{
    /// <summary>Protocol versions that must work (handshake-based revisions used by today's clients).</summary>
    public static TheoryData<string> ProtocolVersions => ["2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25"];

    /// <summary>Additionally the handshake-free revision used by current Claude Code (no initialize, no ping).</summary>
    public static TheoryData<string> AllProtocolVersions => ["2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25", "2026-07-28"];

    [Theory]
    [MemberData(nameof(ProtocolVersions))]
    public async Task Initialize_ReportsServerIdentityAndCapabilities(string protocolVersion)
    {
        await using var session = await Session.StartAsync(protocolVersion);

        session.Client.NegotiatedProtocolVersion.ShouldBe(protocolVersion);
        var info = session.Client.ServerInfo.ShouldNotBeNull();
        info.Name.ShouldBe(OutlookMcpServerSetup.ServerName);
        info.Version.ShouldBe("1.2.3");
        session.Client.ServerInstructions.ShouldBe(OutlookMcpServerSetup.Instructions);
        session.Client.ServerCapabilities.Tools.ShouldNotBeNull().ListChanged.ShouldBe(true);
    }

    [Theory]
    [MemberData(nameof(ProtocolVersions))]
    public async Task Ping_Succeeds(string protocolVersion)
    {
        await using var session = await Session.StartAsync(protocolVersion);

        await session.Client.PingAsync(cancellationToken: TestContext.Current.CancellationToken);
    }

    [Theory]
    [MemberData(nameof(AllProtocolVersions))]
    public async Task ListTools_IsEmptyInMilestone1(string protocolVersion)
    {
        await using var session = await Session.StartAsync(protocolVersion);

        var tools = await session.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllProtocolVersions))]
    public async Task ClientSession_IdentifiesClient(string protocolVersion)
    {
        await using var session = await Session.StartAsync(protocolVersion);
        await session.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        var client = session.Services.GetRequiredService<ClientSession>().Client.ShouldNotBeNull();
        client.Name.ShouldBe("test-client");
        client.Version.ShouldBe("1.0");
    }

    private sealed class Session : IAsyncDisposable
    {
        private readonly AnonymousPipeServerStream _clientToServer;
        private readonly AnonymousPipeServerStream _serverToClient;
        private readonly IHost _host;

        private Session(AnonymousPipeServerStream clientToServer, AnonymousPipeServerStream serverToClient, IHost host, McpClient client)
        {
            _clientToServer = clientToServer;
            _serverToClient = serverToClient;
            _host = host;
            Client = client;
        }

        public McpClient Client { get; }

        public IServiceProvider Services => _host.Services;

        public static async Task<Session> StartAsync(string protocolVersion)
        {
            var ct = TestContext.Current.CancellationToken;
            var clientToServer = new AnonymousPipeServerStream(PipeDirection.Out);
            var serverToClient = new AnonymousPipeServerStream(PipeDirection.In);
            var serverInput = new AnonymousPipeClientStream(PipeDirection.In, clientToServer.ClientSafePipeHandle);
            var serverOutput = new AnonymousPipeClientStream(PipeDirection.Out, serverToClient.ClientSafePipeHandle);

            var builder = Host.CreateEmptyApplicationBuilder(settings: null);
            builder.Services.AddOutlookMcpServer("1.2.3").WithStreamServerTransport(serverInput, serverOutput);
            var host = builder.Build();
            await host.StartAsync(ct);

            var client = await McpClient.CreateAsync(
                new StreamClientTransport(clientToServer, serverToClient),
                new McpClientOptions
                {
                    ClientInfo = new Implementation { Name = "test-client", Version = "1.0" },
                    ProtocolVersion = protocolVersion,
                },
                cancellationToken: ct);

            return new Session(clientToServer, serverToClient, host, client);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _host.StopAsync(CancellationToken.None);
            _host.Dispose();
            await _clientToServer.DisposeAsync();
            await _serverToClient.DisposeAsync();
        }
    }
}
