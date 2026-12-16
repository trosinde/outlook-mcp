# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [SemVer](https://semver.org/) and
come from the Git tag.

## [Unreleased]

### Added
- `outlook_mail_save_attachments`: saves the attachments of a mail into a folder listed under **Settings → Allowed
  attachment folders** and returns the text of txt, md, csv, docx, xlsx, pptx and pdf files. Asks for approval until
  you allow it; stays available in read-only mode. New error code `TARGET_NOT_ALLOWED`.
- `outlook_mail_list` and `outlook_mail_get` return `conversation_id` and `last_modified`.

### Changed
- Settings file schema 3: `allowed_attachment_folders` (empty) and a per-tool level «Ask» for
  `outlook_mail_save_attachments` are added to existing files.

## [0.6.0] - 2026-12-12

### Added
- MCP clients: GitHub Copilot CLI – write to `~/.copilot/mcp-config.json`, copy the `copilot mcp add` command, setup
  prompt.
- MCP clients: OpenCode on Windows in addition to WSL (switch **Windows | WSL**). The format of the file is detected
  (1.x: under `mcp`, 2.x: under `mcp` → `servers`) and the entry is written on that level; other servers are never
  moved. “check” when the entry is on both levels.
- MCP clients: VS Code workspace file (`.vscode/mcp.json`), **Copy path**, and a note that the path of the portable
  version changes when its folder is moved.
- Overview: list of all clients with “active”, “set up” or “not set up” and **Connect**.

### Changed
- MCP clients: three cards – Claude, GitHub Copilot, OpenCode – each with a toggle between CLI and Desktop and a status
  dot on both halves, the same page as in the other MCP servers. The setup prompt can be read on the page
  (**Show prompt**), and each side shows a test question instead of the list “Try it”.
- **Register** is now called **Run** (Claude Code), **Write to config** or **User mcp.json** (VS Code).
- An entry `outlook` that starts another program no longer counts as set up, and **Remove** leaves it alone.
- A moved program folder is reported on the Overview only; **Register again** there also covers Copilot CLI and OpenCode.

## [0.5.6] - 2026-12-11

### Added
- Security scanning: CodeQL (C#) and a dependency scan (CycloneDX SBOM, Grype) on every pull request, on `main` and
  weekly. Each release ships its SBOM as `OutlookMcp-<version>-sbom.cdx.json` (hash in `SHA256SUMS.txt`) and fails
  on high or critical findings.

### Fixed
- Screenshots in the manual and the README show the new vacation placeholders.
- Manual: meetings the organizer cancelled are not declined.

## [0.5.5] - 2026-12-11

### Added
- Vacation page: invitations you rejected in the pop-up are listed under **Rejected by you**; **Offer again**
  undoes the rejection, so the invitation can be declined after all. Audited with result `reset`.

### Fixed
- Vacation page: after **Check now** in mode Ask or Automatic, invitations the check had just declined stayed in the
  list, and **Decline** on them failed. The list now shows only open invitations, and a decline is never sent twice.

## [0.5.4] - 2026-12-11

### Added
- Vacation template: `{organizer_last_name}`, `{my_first_name}`, `{my_last_name}`.

### Fixed
- First and last names in the decline text come from the Exchange address book, so display names like
  "Muster Max Department" give the right first name; `{my_name}` is your name, no longer your mail address.
- Meetings the organizer cancelled ("Canceled: …") are no longer listed as invitations to decline.

## [0.5.3] - 2026-12-11

### Fixed
- Screenshots in the manual and the README show the vacation page with **Decline** and **Decline all**; the
  footer shows the released version.

## [0.5.2] - 2026-12-11

### Added
- Vacation page: each found invitation shows its decline text (editable) with **Decline**; **Decline all** for the
  whole list. Works in every mode, not in Read only.

### Fixed
- **Check now** ran with the last saved mode, so a mode chosen but not yet saved (e.g. Automatic) did nothing.
  Check now now saves the page first.

## [0.5.1] - 2026-12-10

### Fixed
- Tray menu: **Vacation decline** next to the other page links under **Open manager**.
- Screenshots of the main window pages in the manual and the README; the footer in the pictures shows the released
  version; the vacation page is no longer cut off at the bottom.

## [0.5.0] - 2026-12-10

### Added
- Main window like the other MCP servers (OpenSpec change `add-main-window`): **Overview**, **Accounts**,
  **MCP clients**, **Tools & permissions**, **Log**, **Vacation decline** and **Settings**; footer with version and
  update. Opens from **Open manager** in the tray menu or a double-click on the icon; closing hides it.
- MCP clients: register Claude Code (via `claude`), Claude Desktop and VS Code by click with a backup copy, remove,
  copy snippet or prompt (OpenCode in WSL); first start opens this page with a welcome banner. No setup wizard.
- Overview detects a moved program folder and registers the clients again.
- Log page with filters, details and CSV export; **Recent declines** in the tray opens it filtered on the helper.
- Update from the window: the installed version checks GitHub releases at start and every 6 hours.
- `default_account` in settings.json: sender for tools that get no account (page **Accounts**).
- Approval dialog: **View in window** shows the whole text (never logged).
- Tray menu: direct entries for Accounts, Tools & permissions, MCP clients and Log; **Restart**.
- Overview names the connected clients.

### Changed
- The vacation page is a page of the main window instead of its own window.

## [0.4.0] - 2026-12-10

### Changed
- Tray menu like the other MCP servers: coloured status dot under the title, **Classic Outlook** and
  **Vacation decline** with coloured state labels, ✓ for switches; opens with a left or right click.
- Vacation page: **Check now** shows a progress bar (appointments read, matches of the vacation rules, invitations
  checked and handled) and then what it found. In mode Off it lists periods and invitations without declining.
- README in the style of the other MCP servers: picture first, features with screenshots, get started in four
  steps. `tools/Screenshots` also renders the README pictures to `docs/assets`.

## [0.3.1] - 2026-12-10

### Added
- Screenshots in the manual (tray menu, approval dialog, vacation page and pop-up), rendered from the real views with
  placeholder data by `tools/Screenshots`; workflow `screenshots.yml` renders them on every Manager change.

### Fixed
- Vacation page: placeholder buttons lost their underscore (`{organizer_first_name}` showed as
  `{organizerfirst_name}`); the rule type list is found without depending on the window.

## [0.3.0] - 2026-12-10

### Added
- Vacation decline (OpenSpec change `add-vacation-decline`, decision 0021): the Manager declines invitations of others
  that start in your vacation. Vacation by rules (category or tag, optionally all-day / out of office only; default
  category `Ferien`), periods merged across weekends, modes Off (default), Report only, Ask (pop-up with editable text
  and toast) and Automatic; Read only only reports. Decline template with placeholders, page "Vacation decline" from
  the tray, every action in the audit log without the decline text, no double handling after a restart.
- Outlook health in the tray: checked every 30 s without starting Outlook; the icon is red unless Outlook is ready and
  the status line names the reason (not running, only new Outlook, not installed, no profile, security prompt).
- Tray: vacation helper line, switch on/off, "Vacation decline…" and "Recent declines".

### Changed
- `settings.json` schema 2: new section `vacation_decline`; older files are migrated on start.

## [0.2.0] - 2026-12-10

### Changed
- Aligned with the other MCP servers (AzDO, SonarQube, Polarion): OpenSpec change `align-with-mcp-family`.
- English only: UI, server messages, manual, README, developer docs (decision 0018). The language setting is dropped.
- Audit log and technical log moved to `%LOCALAPPDATA%\OutlookMcpData`; the Manager moves existing data once on its
  first start (decision 0020).
- CI is `ci.yml` with the checks `Build and test (Windows)`, `OpenSpec validate` and
  `Core tests (Linux) and licences`. Pull requests no longer build a zip.

### Added
- Release pipeline like the other servers (decision 0019): signed binaries, Velopack per-user setup
  `OutlookMcp-win-Setup.exe`, portable zip, user manual as PDF, `SHA256SUMS.txt`; signature check and a signing test
  workflow.
- Uninstalling the setup removes the autostart entry of the installed copy.
- User manual in `docs/manual/`.
- Repository secured: settings, security features, ruleset "main protection" and the release signing certificate
  (`build/signing/OutlookMcp.cer`, thumbprint in `SECURITY.md`).
- `build/Setup-Repository.ps1` and `build/Test-RepositorySetup.ps1`: repository settings, security features, ruleset
  "main protection" and an own code signing certificate, applied and audited by script.
- MIT licence, `SECURITY.md`, `CONTRIBUTING.md`, pull request template, licence check (no GPL/AGPL).

### Milestone 3 (write tools and permissions)
- The 16 changing tools (drafts also as replies, categories, flags, send, reply, delete; appointments, meetings,
  update, cancel, decline, delete, `delete_safe`).
- Permissions per group with per-tool overrides, read only, approval by dialog and Windows toast (120 s),
  "Always allow for this session".
- Audit log of all calls in `audit.db` (without mail text), kept 30 days.
- `settings.json` with schema version, migration and atomic writes.
- Tray: yellow icon for a pending approval, "Read only", "Pending approvals".
- Markdown → HTML without raw HTML; log level debug ends after 24 h.
- Fixed: single projects built into `artifacts\app\` instead of `artifacts\app\<Configuration>\`.

### Milestone 2 (Core and read tools)
- `outlook_mail_list_accounts`, `outlook_mail_list` (with filter `category`), `outlook_mail_list_categories`,
  `outlook_mail_get`, `outlook_calendar_list`, `outlook_calendar_get`, `outlook_calendar_check_availability`,
  `outlook_calendar_suggest_alternative`.
- Exchangeable Outlook connection: interfaces in Core, COM adapter (late binding, own STA thread, watchdog for security
  prompts), fake adapter, shared contract tests. The Manager loads the adapter by name at runtime.

### Milestone 1 (scaffold)
- Solution with six projects, central build settings, OpenSpec with the transferred specification.
- `OutlookMcp.exe` relays stdio to the Manager and starts it when needed (max. 15 s).
- `OutlookMcpManager.exe` with tray icon, one instance per user, pipe for the own user only, MCP server and file log.
- Tray menu "Start with Windows" (HKCU\…\Run) and "Exit".

[Unreleased]: https://github.com/trosinde/outlook-mcp/compare/v0.6.0...HEAD
[0.6.0]: https://github.com/trosinde/outlook-mcp/compare/v0.5.6...v0.6.0
[0.5.6]: https://github.com/trosinde/outlook-mcp/compare/v0.5.5...v0.5.6
[0.5.5]: https://github.com/trosinde/outlook-mcp/compare/v0.5.4...v0.5.5
[0.5.4]: https://github.com/trosinde/outlook-mcp/compare/v0.5.3...v0.5.4
[0.5.3]: https://github.com/trosinde/outlook-mcp/compare/v0.5.2...v0.5.3
[0.5.2]: https://github.com/trosinde/outlook-mcp/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/trosinde/outlook-mcp/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/trosinde/outlook-mcp/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/trosinde/outlook-mcp/compare/v0.3.1...v0.4.0
[0.3.1]: https://github.com/trosinde/outlook-mcp/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/trosinde/outlook-mcp/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/trosinde/outlook-mcp/releases/tag/v0.2.0
