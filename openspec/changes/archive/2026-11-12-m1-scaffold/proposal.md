# Proposal: m1-scaffold (Milestone 1 – Gerüst)

## Why

Milestones 2 to 5 need a solution, a build that enforces the spec's constraints, a pipeline and the real process model to build on. Milestone 1 delivers exactly that, plus an empty MCP server that already answers over stdio through bridge and manager. On the owner's request it also makes the manager start with Windows.

## What Changes

- Solution `OutlookMcp.slnx` with the six projects of spec section 3: Core, Outlook (empty), Manager, Stdio, Tests, IntegrationTests.
- Shared build settings: .NET 10 SDK pinned in `global.json`, C# 14, nullable, warnings as errors, analyzers `latest-recommended`, central package versions.
- `OutlookMcp.exe`: relays stdio byte for byte to the manager's per-user pipe, starts the manager when it is missing and waits at most 15 s.
- `OutlookMcpManager.exe`: one instance per user (mutex), pipe server restricted to the own user and closed to the network, MCP server without tools (`tools/list` is empty, `listChanged` announced), Serilog file log, tray icon.
- Tray menu with status line, **«Mit Windows starten»** (HKCU Run entry pointing at the actual exe) and **«Beenden»**.
- `OUTLOOKMCP_INSTANCE` separates test instances (pipe, mutex, data folders) from the real one.
- GitHub Actions on Windows: OpenSpec validation, build, tests with coverage, self-contained publish, ZIP artifact; a Linux job proves R11.
- OpenSpec set up; the owner's specification transferred to `openspec/specs/` (10 capabilities).
- Docs: `CLAUDE.md`, `README.md`, `CHANGELOG.md`, `docs/architecture.md`, decisions 0001–0007.

## Out of Scope

- Any Outlook access, store interfaces, fake adapter, contract tests and tools (milestone 2 and 3).
- Permissions, approvals, audit database, settings.json (milestone 3).
- Window and all pages, the full tray menu, tray icon states yellow and red, language setting (milestone 4).
- Velopack installer, GitHub releases, signing switch, acceptance tests (milestone 5).
- Coverage threshold enforcement: coverage is measured and uploaded; the 80 % gate starts when Core has real logic (milestone 2).

## Acceptance criteria (spec section 9) this change contributes to

- «Build, Tests, Installer und ZIP laufen in der Pipeline ohne manuelle Schritte»: build, tests and ZIP yes; installer in milestone 5.
- «Zwei Clients gleichzeitig ohne Fehler»: process model proven by an integration test with two bridges; with real tools in later milestones.
- «Installation und Start ohne Admin-Rechte»: manifest `asInvoker`, HKCU only; full check with the installer in milestone 5.
- «Deinstallation hinterlässt keinen Autostart-Eintrag»: autostart can be switched off in the tray; uninstall in milestone 5.
- «ZIP-Variante … aus einem beliebigen Ordner»: autostart uses the actual folder of the exe.

## Capabilities

### New Capabilities

None. The baseline in `openspec/specs/` was transferred from the owner's specification as the starting state.

### Modified Capabilities

- `architecture`: bridge relays bytes without parsing; test instances are isolated.
- `configuration`: autostart state is read from the registry; autostart starts into the tray.
- `ui`: tray menu gains «Mit Windows starten» (owner request of 2026-11-12).
- `deployment`: central build settings; specs validated in CI.

## Impact

- New repository content only; nothing existing changes.
- Packages: ModelContextProtocol 2.4.0, Microsoft.Extensions.Hosting 10.0.15, Serilog 4.4.0, Serilog.Extensions.Hosting 10.0.0, Serilog.Sinks.File 7.0.0, H.NotifyIcon.Wpf 2.4.1, CommunityToolkit.Mvvm 8.4.2; tests: xunit.v3 4.0.3, Microsoft.Testing.Extensions.CodeCoverage 18.12.0.
- Writes to HKCU\Software\Microsoft\Windows\CurrentVersion\Run only when the user ticks «Mit Windows starten».
