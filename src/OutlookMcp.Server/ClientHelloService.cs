using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using OutlookMcp.Core.Ipc;
using OutlookMcp.Core.Mcp;

namespace OutlookMcp.Server;

/// <summary>
/// As soon as the MCP client is known (see <see cref="ClientSession"/>), tells the manager which
/// client this process serves. Runs in the background so the client never waits for the pipe.
/// </summary>
internal sealed partial class ClientHelloService(
    ClientSession session,
    ManagerLink link,
    ServerVersion version,
    ILogger<ClientHelloService> logger) : IHostedService, IDisposable
{
    private readonly CancellationTokenSource _stopping = new();
    private Task _helloTask = Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        session.Identified += OnIdentified;
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        session.Identified -= OnIdentified;
        await _stopping.CancelAsync().ConfigureAwait(false);
        try
        {
            await _helloTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    public void Dispose() => _stopping.Dispose();

    private void OnIdentified(object? sender, Implementation client)
    {
        LogClient(client.Name, client.Version);
        var hello = new HelloMessage(client.Name, client.Version, Environment.ProcessId, version.Value);
        _helloTask = Task.Run(() => link.TrySendAsync(hello, _stopping.Token), _stopping.Token);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "MCP client {ClientName} {ClientVersion} connected")]
    private partial void LogClient(string clientName, string? clientVersion);
}
