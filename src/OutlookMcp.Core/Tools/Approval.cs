namespace OutlookMcp.Core.Tools;

/// <summary>What the approval dialog and toast show (spec section 5: tool, client, account, recipients, subject, text start).</summary>
/// <param name="FullText">Whole text for "View in window"; only shown on screen, never written to any log.</param>
public sealed record ApprovalRequest(
    Guid Id,
    string Tool,
    string Client,
    string? Account,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string? Subject,
    string? TextStart,
    DateTimeOffset ExpiresAt,
    string? FullText = null);

public enum ApprovalAnswer
{
    Approved,

    /// <summary>Approved, and "Always allow for this session" was ticked.</summary>
    ApprovedForSession,

    Denied,
    TimedOut,
}

/// <summary>Shows a request to the user; implemented by the manager (dialog + toast), faked in tests.</summary>
public interface IApprovalService
{
    /// <summary>Must return <see cref="ApprovalAnswer.TimedOut"/> once <see cref="ApprovalRequest.ExpiresAt"/> has passed.</summary>
    Task<ApprovalAnswer> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken);
}
