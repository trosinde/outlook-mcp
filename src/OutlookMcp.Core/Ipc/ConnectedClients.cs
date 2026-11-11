using System.Collections.Concurrent;

namespace OutlookMcp.Core.Ipc;

/// <summary>A server process currently connected to the manager.</summary>
public sealed record ConnectedClient(Guid ConnectionId, string ClientName, string? ClientVersion, int ProcessId, string ServerVersion, DateTimeOffset ConnectedAt);

/// <summary>Thread-safe list of server processes connected to the manager, fed by the pipe server.</summary>
public sealed class ConnectedClients(TimeProvider? timeProvider = null)
{
    private readonly ConcurrentDictionary<Guid, ConnectedClient> _clients = new();
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    /// <summary>Raised after a client was added or removed. May be raised on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Snapshot ordered by connection time.</summary>
    public IReadOnlyList<ConnectedClient> Current => [.. _clients.Values.OrderBy(c => c.ConnectedAt)];

    /// <summary>Registers or updates the client of a pipe connection.</summary>
    public ConnectedClient Register(Guid connectionId, HelloMessage hello)
    {
        ArgumentNullException.ThrowIfNull(hello);
        var client = new ConnectedClient(connectionId, hello.ClientName, hello.ClientVersion, hello.ProcessId, hello.ServerVersion, _time.GetUtcNow());
        _clients[connectionId] = client;
        Changed?.Invoke(this, EventArgs.Empty);
        return client;
    }

    /// <summary>Removes the client of a closed pipe connection. Unknown ids are ignored.</summary>
    public void Remove(Guid connectionId)
    {
        if (_clients.TryRemove(connectionId, out _))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
