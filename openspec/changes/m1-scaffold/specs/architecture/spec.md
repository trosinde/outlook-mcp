## ADDED Requirements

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
