namespace OutlookMcp.Core.Stores;

/// <summary>A failure with one of the fixed codes of <see cref="ErrorCodes"/>; the message goes to the client.</summary>
public sealed class OutlookException : Exception
{
    public OutlookException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    public OutlookException()
        : this(ErrorCodes.OutlookNotRunning, "Outlook is not available.")
    {
    }

    public OutlookException(string message)
        : this(ErrorCodes.OutlookNotRunning, message)
    {
    }

    public OutlookException(string message, Exception innerException)
        : this(ErrorCodes.OutlookNotRunning, message, innerException)
    {
    }

    public string Code { get; }

    public static OutlookException NotFound(string what) => new(ErrorCodes.NotFound, $"{what} not found.");

    public static OutlookException Invalid(string message) => new(ErrorCodes.InvalidArgument, message);
}
