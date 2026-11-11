using System.Text.Json.Serialization;

namespace OutlookMcp.Core.Ipc;

/// <summary>
/// A message on the named pipe between an MCP server process and the manager.
/// Serialized as one JSON object per line with a <c>type</c> discriminator.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(ToolEventMessage), "event")]
[JsonDerivedType(typeof(ApprovalRequestMessage), "approval_request")]
[JsonDerivedType(typeof(ApprovalResponseMessage), "approval_response")]
[JsonDerivedType(typeof(ApprovalCancelMessage), "approval_cancel")]
public abstract record IpcMessage;

/// <summary>Sent by a server process after the MCP handshake.</summary>
/// <param name="ClientName">Client name from MCP <c>initialize</c>, e.g. <c>claude-code</c>.</param>
/// <param name="ClientVersion">Client version from MCP <c>initialize</c>, if known.</param>
/// <param name="ProcessId">Process id of the server process.</param>
/// <param name="ServerVersion">Version of the server process.</param>
public sealed record HelloMessage(string ClientName, string? ClientVersion, int ProcessId, string ServerVersion) : IpcMessage;

/// <summary>A finished tool call, for the audit log. Never contains mail bodies.</summary>
public sealed record ToolEventMessage(
    DateTimeOffset Timestamp,
    string ClientName,
    string Tool,
    string? Account,
    IReadOnlyDictionary<string, string?> Parameters,
    string Result,
    bool ApprovalRequired,
    string? ApprovedBy) : IpcMessage;

/// <summary>Asks the manager to show an approval dialog.</summary>
public sealed record ApprovalRequestMessage(
    Guid RequestId,
    string ClientName,
    string Tool,
    string? Account,
    IReadOnlyList<string> Recipients,
    string? Subject,
    string? BodyPreview) : IpcMessage;

/// <summary>The user's decision for an approval request.</summary>
public sealed record ApprovalResponseMessage(Guid RequestId, bool Approved, bool AllowForSession) : IpcMessage;

/// <summary>The server no longer waits for the decision (call cancelled or timed out).</summary>
public sealed record ApprovalCancelMessage(Guid RequestId) : IpcMessage;
