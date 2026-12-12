## MODIFIED Requirements

### Requirement: Page Übersicht

The page Übersicht SHALL show the status of server and Outlook, the key figures calls today, errors in 24 hours, open approvals and visible accounts, the active clients and hints such as "neues Outlook erkannt". It SHALL list Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode with "active", "set up" or "not set up" and the link "Connect" to the page MCP clients.

#### Scenario: New Outlook
- **WHEN** the new Outlook is detected
- **THEN** the overview shows a hint

#### Scenario: All clients listed
- **WHEN** Claude Code is connected, Copilot CLI has an entry and the other clients have none
- **THEN** the overview shows "active" for Claude Code, "set up" for Copilot CLI and "not set up" for the others

### Requirement: Page MCP-Clients

The page MCP-Clients SHALL show "Connect MCP clients", the note that each client starts `OutlookMcp.exe` itself and that account data and mail addresses stay in the user profile, the program path with a note and "Copy path", and one card per tool: Claude, GitHub Copilot, OpenCode. On first start the welcome banner SHALL be a card above the tool cards.

#### Scenario: Register Claude Code
- **WHEN** the user clicks "Run" on the Claude Code side
- **THEN** Claude Code is registered with its own command line and then lists the allowed tools

#### Scenario: Path shown
- **WHEN** the installed version runs
- **THEN** the path `%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe` is shown (expanded) with "The path stays the same after updates. Every change makes a backup of the client file first."

#### Scenario: Portable path
- **WHEN** the portable version runs
- **THEN** the note reads "Portable: the path changes when the folder is moved – then add the server again. Every change makes a backup of the client file first."

#### Scenario: Copy prompt
- **WHEN** the user clicks "Copy prompt" on the OpenCode side while the prompt is folded
- **THEN** the full OpenCode setup prompt is on the clipboard

### Requirement: Client entries are changed safely

Registering or removing a client SHALL change only the entry outlook, SHALL copy the file to a backup first, SHALL refuse a file that is not valid JSON and SHALL keep every other entry, comment and setting.

#### Scenario: Other servers stay
- **WHEN** the Claude Desktop configuration has other MCP servers and the user clicks "Write to config"
- **THEN** a backup exists, the other servers are unchanged and outlook points to the actual OutlookMcp.exe

## ADDED Requirements

### Requirement: CLI and Desktop toggle

Each tool card SHALL have a toggle between its command-line and desktop side ("Claude Code | Claude Desktop", "Copilot CLI | VS Code", "OpenCode | OpenCode Desktop") with a status dot on each side. It SHALL start on the command-line side and show one side at a time.

#### Scenario: Toggle side
- **WHEN** the user clicks "Claude Desktop" on the Claude card
- **THEN** the card shows the Claude Desktop side with its status, entry and prompt

### Requirement: Content of a side

A side SHALL show its name, "CLI" or "Desktop", the status, the location, the entry, the actions, the section "Setup prompt" with its target, "Show prompt"/"Hide prompt" and "Copy prompt", and the test question. The status SHALL be "set up", "not set up", "check" or "File faulty". The prompt text SHALL be folded by default.

#### Scenario: Unfold prompt
- **WHEN** the user clicks "Show prompt"
- **THEN** the prompt text is shown and the button reads "Hide prompt"
