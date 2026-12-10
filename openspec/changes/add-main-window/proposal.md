## Why

The Manager still has no window. Everything beyond the tray needs `settings.json` or a manual client setup: there is
no way to register the server in Claude Code, Claude Desktop, VS Code or OpenCode by click, to change Allowed / Ask /
Blocked, to hide an account, to read the log or to update. The other MCP servers (AzDO, SonarQube, Polarion) all
have this window; the UI template (artboards 1–6, 9, 10) has been complete since 2026-12-10. The owner asked on
2026-12-10 to build all pages now and to leave out a setup wizard: Outlook needs no server address or token, so the
welcome banner on the MCP clients page is enough (artboard 9).

## What Changes

- Main window with navigation on the left: **Overview**, **Accounts**, **MCP clients**, **Tools & permissions**,
  **Log**, **Vacation decline**, **Settings**; footer with installation type, version and update.
- **Overview**: Outlook and server status, calls today, errors in 24 h, open approvals, visible accounts, active
  clients, hints (new Outlook, Outlook not usable, folder moved → register again).
- **Accounts**: every mailbox with visibility for mail and calendar, the default sender, connection test.
- **MCP clients**: Claude Code (via the `claude` CLI or copy), Claude Desktop and VS Code (write with backup,
  remove), OpenCode in WSL (copy snippet or prompt); detects existing entries; welcome banner on first start.
- **Tools & permissions**: level per group, override per tool, read only, approval timeout, session exceptions.
- **Log**: filter by text, tool, client, result and period; details; CSV export; "Recent declines" opens it
  filtered on the vacation helper.
- **Vacation decline**: the existing page moves into the window (own window removed).
- **Settings**: start with Windows, audit retention, log level (debug for 24 h), version and update check
  (Velopack, GitHub releases), open data and log folders.
- Tray: "Open manager" at the top, direct entries for Accounts, Tools & permissions, MCP clients and Log,
  Restart; double-click opens the window on Overview, closing hides to the tray.
- Approval dialog: View in window shows the whole text (artboard 8).
- Overview names the connected clients (handshake names).
- New setting `default_account`: account used when a tool gets no account.
- No setup wizard.

## Capabilities

### Modified Capabilities
- `ui`: names of the pages in English, tray opens the window, log filter for the vacation helper.
- `configuration`: default sender.
- `deployment`: update check in the window.
- `permissions`: View in window in the approval dialog.

## Impact

- Core (tests first): `Clients/` (JSONC editor, client setup with backup, moved-folder check), `Audit` query and CSV,
  overview figures, default account in account resolution.
- Manager: `MainWindow`, view models and views per page, update service, tray entries.
- No new package (Velopack, CommunityToolkit.Mvvm, H.NotifyIcon, Sqlite are already in use).
