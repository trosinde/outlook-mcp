using System.Text;

namespace OutlookMcp.Core.Ipc;

/// <summary>
/// Reads and writes newline-delimited <see cref="IpcMessage"/>s on a duplex stream
/// (in production a named pipe). Writes are serialized; reads are expected from one loop.
/// </summary>
public sealed class IpcChannel : IAsyncDisposable
{
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Stream _stream;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public IpcChannel(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _reader = new StreamReader(stream, s_utf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        _writer = new StreamWriter(stream, s_utf8, leaveOpen: true) { NewLine = "\n", AutoFlush = false };
    }

    /// <summary>Writes one message followed by a line break and flushes.</summary>
    public async Task WriteAsync(IpcMessage message, CancellationToken cancellationToken = default)
    {
        var line = IpcSerializer.Serialize(message);
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
            await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Reads the next message, or <see langword="null"/> when the other side closed the stream.</summary>
    /// <exception cref="IpcFormatException">The next line is not a valid message.</exception>
    public async Task<IpcMessage?> ReadAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                return null;
            }

            if (line.Length > 0)
            {
                return IpcSerializer.Deserialize(line);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _reader.Dispose();
        await _writer.DisposeAsync().ConfigureAwait(false);
        await _stream.DisposeAsync().ConfigureAwait(false);
        _writeLock.Dispose();
    }
}
