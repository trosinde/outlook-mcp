# ui Specification

## Purpose

Tray and WPF window (owner spec section 6). The binding template is the "Outlook MCP Manager - UI-Proposal" with 8 screens: Übersicht, Konten, MCP-Clients, Tools & Rechte, Protokoll, Einstellungen, Tray-Menü, Freigabe-Dialog mit Toast. Names and numbers in it are placeholders.

## Requirements

### Requirement: Window follows the UI template

The WPF window SHALL follow the UI template in layout and controls: Windows 11 window, navigation on the left, status at the top, footer with installation type, version and update. Labels SHALL be English (decision 0018). Deviations SHALL need the owner's approval. All configuration SHALL be possible in the window.

#### Scenario: Navigation
- **WHEN** the window is opened
- **THEN** the navigation shows Overview, Accounts, MCP clients, Tools & permissions, Log, Vacation decline and Settings

### Requirement: Page Übersicht

The page Übersicht SHALL show the status of server and Outlook, the key figures calls today, errors in 24 hours, open approvals and visible accounts, the active clients and hints such as "neues Outlook erkannt". It SHALL list Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode with "active", "set up" or "not set up" and the link "Connect" to the page MCP clients.

#### Scenario: New Outlook
- **WHEN** the new Outlook is detected
- **THEN** the overview shows a hint

#### Scenario: All clients listed
- **WHEN** Claude Code is connected, Copilot CLI has an entry and the other clients have none
- **THEN** the overview shows "active" for Claude Code, "set up" for Copilot CLI and "not set up" for the others

### Requirement: Page Konten

The page Konten SHALL list the detected mailboxes and calendars with a visibility switch each for mail and calendar, the default sender and an Outlook connection test.

#### Scenario: Hide a calendar
- **WHEN** the user switches a calendar invisible and saves
- **THEN** calendar tools no longer return it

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

### Requirement: Page Tools & Rechte

The page Tools & Rechte SHALL list all tools with the levels allowed, ask and blocked, the read-only switch and the approval timeout.

#### Scenario: Timeout setting
- **WHEN** the user sets the approval timeout to 60 seconds
- **THEN** unanswered approvals are denied after 60 seconds

### Requirement: Page Protokoll

The page Protokoll SHALL show a filterable list of all calls, a detail view and an export as CSV.

#### Scenario: Only errors
- **WHEN** the user filters on errors
- **THEN** only failed calls are listed

### Requirement: Page Settings

The page Settings SHALL offer start with Windows, audit retention (default 30 days), log level, and version and update. There SHALL be no language setting.

#### Scenario: Language
- **WHEN** the user opens the page Settings
- **THEN** there is no language choice and all texts are English

#### Scenario: Retention
- **WHEN** the user sets the audit retention to 60 days
- **THEN** settings.json contains audit_retention_days 60 and entries younger than 60 days are kept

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

### Requirement: Technology of the UI

The UI SHALL use MVVM with CommunityToolkit.Mvvm and the built-in Fluent theme, SHALL follow the Windows light/dark setting, SHALL take all texts from English resources (decision 0018), SHALL be fully usable by keyboard and SHALL keep logic out of code-behind.

#### Scenario: Dark mode
- **WHEN** Windows is set to dark mode
- **THEN** the window and dialogs are dark

#### Scenario: German Windows
- **WHEN** the manager runs on a Windows with German display language
- **THEN** all texts of tray, dialogs and toasts are English

### Requirement: Moved folder is detected

If the folder of the executables was moved, the overview SHALL say so and SHALL offer to register the clients again.

#### Scenario: ZIP folder moved
- **WHEN** the ZIP folder was moved after clients were registered
- **THEN** the overview shows a hint with a button to register the clients again

### Requirement: Tray shows Outlook health

The tray icon SHALL be red for every health state except Ready, yellow when Ready and an approval is open, green otherwise. The first line of the tray menu and the tooltip SHALL name the state in plain words (for example "Outlook is not running", "Only the new Outlook is running", "Outlook asks for access – answer the prompt in Outlook").

#### Scenario: Outlook closed
- **WHEN** the user closes Outlook
- **THEN** within 30 seconds the icon is red and the status line says that Outlook is not running

### Requirement: Tray shows the vacation helper

The tray menu SHALL show the helper's mode, the time of the last scan and the number of declines today, a switch to turn the helper on (last mode) or off, and an entry Recent declines that opens the Log page filtered on the helper.

#### Scenario: Switch off
- **WHEN** the user switches the helper off in the tray
- **THEN** no further scan runs and the page shows mode Off

#### Scenario: Recent declines
- **WHEN** the user clicks Recent declines in the tray menu
- **THEN** the window opens on Log and lists only entries of the client Vacation decline

### Requirement: Page Vacation decline

The window SHALL have a page Vacation decline between Log and Settings with: mode, rules, look-ahead and interval, template with placeholder list, preview with a real candidate, found vacation periods and candidates, and the last declines. The layout SHALL follow artboard 11 of the UI proposal; the approval pop-up SHALL follow artboard 12.

#### Scenario: Try rules first
- **WHEN** the user sets mode Report only and saves
- **THEN** the page lists the found periods and candidates and nothing is declined

### Requirement: Tray menu shows states in colour

The tray menu SHALL open with a left or right click and SHALL show the state in colour like the other MCP servers: a dot in the colour of the tray icon next to the status line, and the rows Classic Outlook and Vacation decline with a coloured state label (green OK or Automatic, yellow attention or Ask, red unusable, grey off). Every colour SHALL come with a word.

#### Scenario: Outlook closed
- **WHEN** Outlook is not running and the user opens the tray menu
- **THEN** the dot under the title is red and the row Classic Outlook shows a red label “Not running”

#### Scenario: Vacation helper running
- **WHEN** the vacation helper is checking the calendar
- **THEN** the row Vacation decline shows the progress below its mode label

### Requirement: Tray menu switches show their state

Every switch that is on (Read only, Vacation decline on, Start with Windows) SHALL show a check mark, pending approvals SHALL show their number as a yellow label, and the menu SHALL close on Escape, when it loses focus and after every choice.

#### Scenario: Switch on
- **WHEN** Read only is on
- **THEN** the entry Read only shows a check mark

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
- **WHEN** the Claude Desktop configuration has other MCP servers and the user clicks "Write to config"
- **THEN** a backup exists, the other servers are unchanged and outlook points to the actual OutlookMcp.exe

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
