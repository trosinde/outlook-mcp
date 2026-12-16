namespace OutlookMcp.Core;

/// <summary>
/// Fixed, adapter-neutral error codes returned to MCP clients (spec section 4).
/// Adapters may add codes; they never replace these.
/// </summary>
public static class ErrorCodes
{
    public const string OutlookNotRunning = "OUTLOOK_NOT_RUNNING";
    public const string NewOutlookUnsupported = "NEW_OUTLOOK_UNSUPPORTED";
    public const string NotFound = "NOT_FOUND";
    public const string DeniedByPolicy = "DENIED_BY_POLICY";
    public const string DeniedByUser = "DENIED_BY_USER";

    /// <summary>A parameter is missing, malformed or out of range.</summary>
    public const string InvalidArgument = "INVALID_ARGUMENT";

    /// <summary>COM adapter: Outlook's Object Model Guard showed a security prompt.</summary>
    public const string SecurityPrompt = "SECURITY_PROMPT";

    /// <summary>COM adapter: Outlook did not answer in time (for example a modal dialog is open).</summary>
    public const string OutlookBusy = "OUTLOOK_BUSY";

    /// <summary>outlook_mail_save_attachments: the target folder is not below an allowed attachment folder.</summary>
    public const string TargetNotAllowed = "TARGET_NOT_ALLOWED";

    public static IReadOnlyList<string> All { get; } =
    [
        OutlookNotRunning,
        NewOutlookUnsupported,
        NotFound,
        DeniedByPolicy,
        DeniedByUser,
        InvalidArgument,
        SecurityPrompt,
        OutlookBusy,
        TargetNotAllowed,
    ];
}
