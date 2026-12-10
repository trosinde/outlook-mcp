# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [SemVer](https://semver.org/) and
come from the Git tag.

## [Unreleased]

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

[Unreleased]: https://github.com/trosinde/outlook-mcp/compare/v0.2.0...HEAD
[0.2.0]: https://github.com/trosinde/outlook-mcp/releases/tag/v0.2.0
