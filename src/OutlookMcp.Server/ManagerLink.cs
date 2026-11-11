using System.IO.Pipes;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Ipc;

namespace OutlookMcp.Server;

/// <summary>
/// Lazy connection to the manager's named pipe. If the manager is not running, one start attempt
/// is made and up to 15 s waited (decision 0002). Without a manager the server keeps working;
/// tools in mode "Nachfragen" are then denied (fail closed, milestone 3).
/// </summary>
internal sealed partial class ManagerLink(IManagerLauncher launcher, ILogger<ManagerLink> logger) : IAsyncDisposable
{
    /// <summary>Maximum wait for a manager that was just started (spec section 3).</summary>
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(15);

    private static readonly TimeSpan s_probeTimeout = TimeSpan.FromMilliseconds(300);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IpcChannel? _channel;
    private bool _startAttempted;

    /// <summary>True when a pipe connection exists.</summary>
    public bool IsConnected => _channel is not null;

    /// <summary>Sends a message; connects (and starts the manager once) if needed.</summary>
    /// <returns>False if no manager is reachable. The message is then dropped.</returns>
    public async Task<bool> TrySendAsync(IpcMessage message, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _channel ??= await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (_channel is null)
            {
                return false;
            }

            try
            {
                await _channel.WriteAsync(message, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (IOException ex)
            {
                LogPipeBroken(ex);
                await _channel.DisposeAsync().ConfigureAwait(false);
                _channel = null;
                return false;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync().ConfigureAwait(false);
        }

        _gate.Dispose();
    }

    private async Task<IpcChannel?> ConnectAsync(CancellationToken cancellationToken)
    {
        var pipeName = PipeNames.ForUser(CurrentUserSid());
        var stream = await TryConnectAsync(pipeName, s_probeTimeout, cancellationToken).ConfigureAwait(false);

        if (stream is null && !_startAttempted)
        {
            _startAttempted = true;
            if (launcher.TryStart())
            {
                stream = await TryConnectAsync(pipeName, StartTimeout, cancellationToken).ConfigureAwait(false);
            }
        }

        if (stream is null)
        {
            LogManagerUnavailable(pipeName);
            return null;
        }

        LogConnected(pipeName);
        return new IpcChannel(stream);
    }

    private static async Task<NamedPipeClientStream?> TryConnectAsync(string pipeName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var stream = new NamedPipeClientStream(
            ".",
            pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await stream.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);
            return stream;
        }
        catch (TimeoutException)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            return null;
        }
        catch (IOException)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }

    private static string CurrentUserSid()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User?.Value ?? throw new InvalidOperationException("Current user has no SID.");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to manager on pipe {PipeName}")]
    private partial void LogConnected(string pipeName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Manager not reachable on pipe {PipeName}; continuing without it")]
    private partial void LogManagerUnavailable(string pipeName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pipe to manager broken")]
    private partial void LogPipeBroken(Exception ex);
}
