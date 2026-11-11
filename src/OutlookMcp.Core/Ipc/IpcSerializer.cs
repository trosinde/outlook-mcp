using System.Text.Json;
using System.Text.Json.Serialization;

namespace OutlookMcp.Core.Ipc;

/// <summary>Serializes <see cref="IpcMessage"/> instances to single JSON lines and back.</summary>
public static class IpcSerializer
{
    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        AllowOutOfOrderMetadataProperties = true,
    };

    /// <summary>Serializes the message to one line of JSON without a line break.</summary>
    public static string Serialize(IpcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return JsonSerializer.Serialize(message, s_options);
    }

    /// <summary>Parses one line of JSON.</summary>
    /// <exception cref="IpcFormatException">The line is not a valid message.</exception>
    public static IpcMessage Deserialize(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        try
        {
            return JsonSerializer.Deserialize<IpcMessage>(line, s_options)
                ?? throw new IpcFormatException("Message is null.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new IpcFormatException("Invalid IPC message.", ex);
        }
    }
}

/// <summary>Raised when a line on the pipe is not a valid <see cref="IpcMessage"/>.</summary>
public sealed class IpcFormatException : Exception
{
    public IpcFormatException()
    {
    }

    public IpcFormatException(string message)
        : base(message)
    {
    }

    public IpcFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
