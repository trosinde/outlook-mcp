using System.IO.Pipes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Ipc;

namespace OutlookMcp.Manager.Services;

/// <summary>
/// Accepts connections from server processes on <c>OutlookMcp-&lt;SID&gt;</c>.
/// <see cref="PipeOptions.CurrentUserOnly"/> restricts the pipe to the current user (no other users, no network).
/// </summary>
internal sealed partial class PipeServerService(PipeName pipeName, ConnectedClients clients, ILogger<PipeServerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogListening(pipeName.Value);
        while (!stoppingToken.IsCancellationRequested)
        {
            var stream = new NamedPipeServerStream(
                pipeName.Value,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await stream.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
                break;
            }

            _ = HandleConnectionAsync(stream, stoppingToken);
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream stream, CancellationToken stoppingToken)
    {
        var connectionId = Guid.NewGuid();
        await using var channel = new IpcChannel(stream);
        try
        {
            while (await channel.ReadAsync(stoppingToken).ConfigureAwait(false) is { } message)
            {
                switch (message)
                {
                    case HelloMessage hello:
                        clients.Register(connectionId, hello);
                        LogHello(hello.ClientName, hello.ProcessId);
                        break;
                    default:
                        // event / approval_* follow in milestone 3.
                        LogUnhandled(message.GetType().Name);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Manager shutting down.
        }
        catch (Exception ex) when (ex is IOException or IpcFormatException)
        {
            LogConnectionFailed(ex);
        }
        finally
        {
            clients.Remove(connectionId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening on pipe {PipeName}")]
    private partial void LogListening(string pipeName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Server process connected: client {ClientName}, pid {Pid}")]
    private partial void LogHello(string clientName, int pid);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Message {Type} not handled yet")]
    private partial void LogUnhandled(string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pipe connection failed")]
    private partial void LogConnectionFailed(Exception ex);
}
