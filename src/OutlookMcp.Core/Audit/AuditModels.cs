namespace OutlookMcp.Core.Audit;

/// <summary>How a call was allowed or why it was not (audit-logging spec: who approved).</summary>
public enum ApprovalSource
{
    /// <summary>Level allowed, no approval needed.</summary>
    Policy,

    /// <summary>Approved in the dialog or the toast.</summary>
    User,

    /// <summary>Allowed by "Für diese Sitzung immer erlauben".</summary>
    Session,

    DeniedByPolicy,
    DeniedByUser,
    TimedOut,
}

/// <param name="Parameters">JSON of the arguments without body text (spec section 5).</param>
/// <param name="Result">"ok" or the error code.</param>
public sealed record AuditEntry(
    DateTimeOffset Time,
    string Client,
    string Tool,
    string Parameters,
    string Result,
    ApprovalSource Approval,
    long DurationMs);

public interface IAuditLog
{
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken);
}
