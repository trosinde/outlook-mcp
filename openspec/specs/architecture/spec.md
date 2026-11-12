# architecture Specification

## Purpose

Process model of the Outlook MCP Server v2: a console bridge per MCP client and one manager per user that owns the only Outlook connection, the MCP logic, permissions, approvals and the audit log (owner spec sections 1, 2 and 3).

## Requirements

### Requirement: Windows-only .NET 10 target

The product SHALL run on Windows 10 and 11 x64 only and SHALL target .NET 10 (net10.0-windows, win-x64) with C# 14, nullable reference types and warnings treated as errors. OutlookMcp.Core and OutlookMcp.Tests SHALL target plain net10.0 and SHALL build under WSL/Linux.

#### Scenario: Build under WSL
- **WHEN** the solution is built on Linux with EnableWindowsTargeting
- **THEN** all projects compile and the Core tests run

#### Scenario: Compiler warning
- **WHEN** a change introduces a compiler or analyzer warning
- **THEN** the build fails

### Requirement: Bridge per client

Each MCP client SHALL start its own OutlookMcp.exe over stdio. The bridge SHALL relay stdio 1:1 to the manager and SHALL contain no MCP, permission, audit or COM logic. If the manager is not running, the bridge SHALL start OutlookMcpManager.exe from its own folder and wait at most 15 seconds for it.

#### Scenario: Manager not running
- **WHEN** a client starts OutlookMcp.exe and no manager runs for this user
- **THEN** the bridge starts the manager and the client's initialize request is answered

#### Scenario: Manager does not come up
- **WHEN** the manager does not answer within 15 seconds
- **THEN** the bridge writes a clear message to stderr and exits with a non-zero code

### Requirement: One manager per user

OutlookMcpManager.exe SHALL run at most once per user, guarded by a mutex. A second start SHALL exit without side effects and leave the first instance running. The manager SHALL have no console window.

#### Scenario: Second start
- **WHEN** the manager is started while it already runs for the same user
- **THEN** the new process exits with code 0 and the first keeps serving clients

### Requirement: Per-user named pipe

Bridge and manager SHALL talk over one named pipe per user. Only the own Windows user SHALL be able to connect; network access to the pipe MUST be denied, and the bridge MUST refuse a pipe owned by another user.

#### Scenario: Other account
- **WHEN** a process of another Windows account tries to open the pipe
- **THEN** access is denied

### Requirement: Shared server state across clients

All client sessions SHALL share one tool registry, one permission state and one audit log in the manager, so several clients can work at the same time without conflicts.

#### Scenario: Two clients
- **WHEN** Claude Code and OpenCode are connected at the same time
- **THEN** both get answers and only one manager process exists

### Requirement: Official MCP SDK over stdio

MCP SHALL be served with the official ModelContextProtocol NuGet package; no own JSON-RPC implementation SHALL be written. MCP over HTTP is out of scope for version 1.

#### Scenario: Handshake
- **WHEN** a client sends initialize
- **THEN** the server answers with server name "outlook" and announces tools with listChanged

### Requirement: Bridge does not read the protocol

The bridge SHALL copy bytes between stdio and the pipe unchanged and SHALL NOT parse MCP messages. It SHALL end as soon as the client closes stdin or the manager closes the pipe, and SHALL write messages for humans only to stderr. The manager SHALL be started so that it does not inherit the bridge's stdio handles.

#### Scenario: Client closes stdin
- **WHEN** the MCP client closes stdin of OutlookMcp.exe
- **THEN** the bridge exits with code 0 and the manager keeps running

#### Scenario: Unknown method
- **WHEN** a client sends a JSON-RPC request with an unknown method through the bridge
- **THEN** the manager answers with a JSON-RPC error

### Requirement: Isolated test instances

When the environment variable OUTLOOKMCP_INSTANCE is set, bridge and manager SHALL use a pipe, a mutex and data folders with that suffix, so tests never touch the user's real manager. The value MUST be 1 to 32 letters, digits or '-'.

#### Scenario: Test next to a real manager
- **WHEN** a test starts the bridge with OUTLOOKMCP_INSTANCE=it-1 while the real manager runs
- **THEN** a separate manager answers and the real one is not contacted
