## Context

Template: SonarQube MCP Manager (same family). Differences: Outlook has no instances, tokens or projects, so the
pages Instances and Projects become Accounts, and the setup wizard is left out. Fluent theme of WPF, as already used
by the dialogs, instead of the hand-made theme of the SonarQube Manager.

## Decisions

### D1 One window, pages as views
`MainWindow` with a ListBox navigation and a `ContentControl`; one view model per page, created once. Closing hides
the window; Exit in the tray ends the Manager. The vacation page becomes a `UserControl` in this window.

### D2 Client setup in Core
JSONC editor and client writer come from the SonarQube Manager (same rules: only the `outlook` entry is changed,
backup `<file>.outlook-mcp-backup-<time>` first, invalid JSON is refused, nothing else in the file changes). Claude
Code is registered with `claude mcp add --scope user outlook -- "<path>\OutlookMcp.exe"`. OpenCode runs in WSL and
cannot be read from Windows: the page shows the snippet and a prompt.

### D3 Moved folder
An entry counts as "moved" when it names an `OutlookMcp.exe` that is not the one next to the running Manager. The
overview then offers "Register again", which rewrites the entries that were found.

### D4 Log
The page reads the audit database (last 30 days, at most 2000 rows) and filters in memory. CSV export uses `;` and
quotes every field; it never adds mail content (the audit log does not store any).

### D5 Updates
Velopack `UpdateManager` with the GitHub releases of trosinde/outlook-mcp, checked at start and every 6 hours;
only shown in the installed version (portable: "Download from GitHub"). Install = download, apply and restart.

### D6 Default sender
`default_account` in settings.json. Tools without `account` take it when it is visible, otherwise the Outlook
default account as before.
