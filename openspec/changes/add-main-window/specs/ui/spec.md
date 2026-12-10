## MODIFIED Requirements

### Requirement: Window follows the UI template

The WPF window SHALL follow the UI template in layout and controls: Windows 11 window, navigation on the left, status at the top, footer with installation type, version and update. Labels SHALL be English (decision 0018). Deviations SHALL need the owner's approval. All configuration SHALL be possible in the window.

#### Scenario: Navigation
- **WHEN** the window is opened
- **THEN** the navigation shows Overview, Accounts, MCP clients, Tools & permissions, Log, Vacation decline and Settings

### Requirement: Tray entry point

The tray icon SHALL be the entry point. Double-click SHALL open the window on Overview. The tray menu SHALL offer the status line, Open manager, direct entries for Accounts, Tools & permissions, MCP clients and Log, open approvals, Read only, Start with Windows (checkable), Restart and Exit. Closing the window SHALL hide it to the tray; the server SHALL keep running. The icon SHALL show the state: green = ready, yellow = approval open, red = Outlook unreachable.

#### Scenario: Close window
- **WHEN** the user closes the window
- **THEN** the window disappears and clients keep getting answers

#### Scenario: Restart
- **WHEN** the user clicks Restart in the tray menu
- **THEN** the manager exits and a new manager starts as soon as the old one is gone

#### Scenario: Autostart from the tray
- **WHEN** the user ticks Start with Windows in the tray menu
- **THEN** an HKCU Run entry for the actual OutlookMcpManager.exe exists and the item shows as checked

### Requirement: Tray shows the vacation helper

The tray menu SHALL show the helper's mode, the time of the last scan and the number of declines today, a switch to turn the helper on (last mode) or off, and an entry Recent declines that opens the Log page filtered on the helper.

#### Scenario: Switch off
- **WHEN** the user switches the helper off in the tray
- **THEN** no further scan runs and the page shows mode Off

#### Scenario: Recent declines
- **WHEN** the user clicks Recent declines in the tray menu
- **THEN** the window opens on Log and lists only entries of the client Vacation decline

## ADDED Requirements

### Requirement: Overview names the connected clients

The page Overview SHALL show the names the connected clients sent in their handshake, in addition to their number and the clients seen today.

#### Scenario: Claude Code connected
- **WHEN** Claude Code is connected
- **THEN** the overview lists it under the MCP server

### Requirement: No setup wizard

The Manager SHALL NOT have a setup wizard. On first start the window SHALL open on MCP clients with a welcome banner that offers to register Claude Code.

#### Scenario: First start
- **WHEN** the Manager starts without settings file
- **THEN** the window opens on MCP clients with the welcome banner and no wizard

### Requirement: Client entries are changed safely

Registering or removing a client SHALL change only the entry outlook, SHALL copy the file to a backup first, SHALL refuse a file that is not valid JSON and SHALL keep every other entry, comment and setting.

#### Scenario: Other servers stay
- **WHEN** the Claude Desktop configuration has other MCP servers and the user clicks Register
- **THEN** a backup exists, the other servers are unchanged and outlook points to the actual OutlookMcp.exe
