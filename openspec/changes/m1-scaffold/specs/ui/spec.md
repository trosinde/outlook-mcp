## MODIFIED Requirements

### Requirement: Tray entry point

The tray icon SHALL be the entry point. Double-click SHALL open the window on Übersicht. Closing the window SHALL hide it to the tray; the server SHALL keep running. The tray menu SHALL offer a status line, Einstellungen öffnen (directly on Konten, Tools & Rechte or MCP-Clients), Nur lesen on/off, open approvals, Protokoll, Mit Windows starten (checkable), Neu starten and Beenden. The icon SHALL show the state: green = ready, yellow = approval open, red = Outlook unreachable.

#### Scenario: Close window
- **WHEN** the user closes the window
- **THEN** the window disappears and clients keep getting answers

#### Scenario: Autostart from the tray
- **WHEN** the user ticks Mit Windows starten in the tray menu
- **THEN** an HKCU Run entry for the actual OutlookMcpManager.exe exists and the item shows as checked
