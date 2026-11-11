# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [SemVer](https://semver.org/lang/de/). Die Version kommt aus dem Git-Tag.

## [Unreleased]

### Added

- Meilenstein 1 – Gerüst: Solution `OutlookMcp.slnx` mit Core, Outlook, Server, Manager und zwei Testprojekten.
- `OutlookMcp.exe --stdio`: MCP-Server über stdio (offizielles SDK 2.4.0), noch ohne Tools. Unterstützt die Protokolle 2024-11-05 bis 2025-11-25 und 2026-07-28.
- Named Pipe `OutlookMcp-<SID>` zwischen Server und Manager mit `hello`-Nachricht; Start des Managers durch den Server.
- `OutlookMcpManager.exe`: Tray-Icon, eine Instanz pro Benutzer, Fenster-Gerüst mit Navigation und Liste verbundener Clients.
- Einstellungen in `%APPDATA%\OutlookMcp\settings.json` mit Schema-Version und atomarem Schreiben.
- GitHub-Actions-Workflow: Build, Tests, Coverage-Gate, Publish und ZIP-Artefakt; Linux-Build für R11.
- Doku: Architektur, Entscheidungen 0001–0009, `CLAUDE.md`.
- OpenSpec (Schema `spec-driven`) mit Change `m1-geruest` für Meilenstein 1.
