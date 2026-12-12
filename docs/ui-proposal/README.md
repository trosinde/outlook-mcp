# UI proposal → WPF views

Source: design canvas "Outlook MCP Manager – UI-Proposal" (https://claude.ai/artifact/8196XXjEWe5UGdDEyyFxtT),
copied on 2026-12-10 after the completeness check below was filled in the canvas (artboards as `*.dc.html`,
layout in `canvas.json`). Names, addresses and numbers in
square brackets are placeholders. The artboards keep their **German** texts; since decision 0018 the application is
English only, so the English labels below are authoritative. The canvas stays the source of truth (CLAUDE.md); a
change to it comes in as an OpenSpec change and is copied here again. Exception: artboard 3 was replaced here first
(change `unify-client-setup`, 2026-12-12), from `ClientsTools.dc.html` of trosinde/AzDO-mcp; the canvas still has to be
updated by the owner.

| Artboard | Content | English page / element | Planned WPF view | State |
|---|---|---|---|---|
| `Main.dc.html` | 1 · Übersicht | Overview | `Pages/OverviewView.xaml` | done (`add-main-window`) |
| `Konten.dc.html` | 2 · Konten | Accounts | `Pages/AccountsView.xaml` | done (`add-main-window`) |
| `Clients.dc.html` | 3 · MCP clients, tool cards (English; same artboard as AzDO MCP, the template of the family) | MCP clients | `Pages/ClientsView.xaml` (banner, no wizard) | done (`unify-client-setup`) |
| `Tools.dc.html` | 4 · Tools & Rechte | Tools & permissions | `Pages/PermissionsView.xaml` | done (`add-main-window`) |
| `Protokoll.dc.html` | 5 · Protokoll | Log | `Pages/LogView.xaml` | done (`add-main-window`) |
| `Einstellungen.dc.html` | 6 · Einstellungen | Settings | `Pages/SettingsView.xaml` | done (`add-main-window`) |
| `Tray.dc.html` | 7 · Tray-Menü | Tray menu and icon | `Tray/TrayMenuWindow.xaml` | done |
| `Freigabe.dc.html` | 8 · Freigabe-Dialog mit Toast | Approval dialog and toast | `Approvals/ApprovalWindow.xaml`, `Approvals/ToastNotifier.cs` | done (M3; "View in window" with the whole text in `add-main-window`) |
| `Erststart.dc.html` | 9 · Erster Start | MCP clients page on first start (welcome banner, "Register Claude Code"). Only the banner is current; it sits above the tool cards of artboard 3 | `Pages/ClientsView.xaml` (banner, no wizard) | done (`add-main-window`) |
| `Zustaende.dc.html` | 10 · Übersicht: Störung und Hinweise | Overview with "Outlook not reachable", "New Outlook detected", "Program folder moved → Register clients again" | `Pages/OverviewView.xaml` | done (`add-main-window`) |
| `Ferien.dc.html` | 11 · Ferien-Absage | Page "Vacation decline" (mode, rules, template, periods, candidates) | `Vacation/VacationDeclineView.xaml` (page of the main window); section "Rejected by you" with **Offer again** added by `reset-rejected-declines`, not in the canvas | done |
| `FerienFreigabe.dc.html` | 12 · Ferien-Absage: Freigabe | Approval pop-up with editable decline text, toast | `Approvals/VacationApprovalWindow.xaml`, `Approvals/ToastNotifier.cs` | done (`add-vacation-decline`) |

Frame of artboards 1–6 (title, navigation on the left, footer "User installation · no admin", "v… · Updates: …"):
`Shell/MainWindow.xaml` (done).

## Allowed / Ask / Blocked

The three levels are implemented and tested since milestone 3; the page **Tools & permissions** changes them
(`add-main-window`).

| Level (artboard) | Effect | Where in the code |
|---|---|---|
| Allowed (Erlaubt) | runs at once | `Policy/PolicyEngine.cs`, `Tools/ToolGate.cs` |
| Ask (Nachfragen) | dialog and toast; no answer within the timeout (default 120 s) → `DENIED_BY_USER` | `ToolGate`, `Approvals/ApprovalService.cs` |
| Blocked (Gesperrt) | not offered in `tools/list`; a call anyway → `DENIED_BY_POLICY` | `PolicyEngine.IsOffered` |

Plus: Read only blocks every changing tool; "Always allow for this session" per tool until restart;
`outlook_calendar_update` asks whenever attendees are affected, even when set to Allowed (Blocked stays blocked). Tests: `GateTests`, `PolicyTests`,
`ApprovalProcessTests`, `ApprovalDialogTests`.

## Completeness check (2026-12-10)

Checked against `openspec/specs/` and the decisions; the gaps were filled in the canvas the same day (artboards
4, 6, 9, 10 and the orange note).

| Requirement | Artboard | Result |
|---|---|---|
| Navigation with six pages (ui) | 1–6 | ✓ |
| Overview: status, calls today, errors 24 h, open approvals, visible accounts, active clients (ui) | 1 | ✓ |
| Overview: hint "new Outlook detected" (ui, scenario) | 10 | ✓ added |
| Overview: moved folder → hint with "register clients again" (ui) | 10 | ✓ added |
| Overview: error state "Outlook not reachable" (tray: red) | 10 | ✓ added |
| Accounts: mail and calendar visibility, default sender, connection test, shared mailboxes hidden (ui, permissions) | 2 | ✓ |
| MCP clients: Claude, GitHub Copilot, OpenCode as CLI and Desktop; write with backup; remove (ui, client-setup) | 3 | ✓ replaced 2026-12-12 |
| First start: settings created, MCP clients page offers Claude Code (deployment) | 9 | ✓ added |
| Tools & permissions: Allowed / Ask / Blocked per group, read only, timeout, session exceptions (ui, permissions) | 4 | ✓ |
| Tools & permissions: override **per tool** in every group (permissions) | 4 | ✓ added: expand a group, "differs" badge, ↺ back to the group |
| Tools & permissions: timeout range 10–3600 s (configuration) | 4 | ✓ added: own value |
| Log: filter, details, CSV export, link to the open approval (ui, audit-logging) | 5 | ✓ |
| Settings: start with Windows, retention, log level, version and update (ui) | 6 | ✓ |
| Settings: no language choice (decision 0018) | 6 | ✓ removed |
| Settings: data folder `%LOCALAPPDATA%\OutlookMcpData`, settings folder `%APPDATA%\OutlookMcp` (decision 0020) | 6 | ✓ corrected |
| Uninstall keeps settings and audit log; "remove everything" = delete both folders (change `align-with-mcp-family`) | 6 | ✓ hint added |
| Tray: status line, open settings on a page, read only, open approvals, log, autostart, restart, exit; green/yellow/red (ui) | 7 | ✓ drawn; code has status, read only, approvals, autostart, exit – the rest is M4 |
| Approval: dialog and toast for the same request, session allow, countdown, "view in window" (permissions) | 8 | ✓ drawn; code lacks the mail text preview and "view in window" (M4) |

Remaining work is code, not design: milestone 4 builds artboards 1–6, 9, 10 and completes 7 and 8.
