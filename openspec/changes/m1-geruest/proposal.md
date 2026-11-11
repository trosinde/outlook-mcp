# Proposal

## Why

Meilenstein 1 aus `docs/spec.md` Abschnitt 11 («Gerüst»): Bevor Tools entstehen, braucht das Projekt eine baubare Solution, CI, Doku und einen MCP-Server, der über stdio antwortet. Dieser Change wurde nachträglich erfasst, als OpenSpec eingeführt wurde; die Umsetzung liegt auf `feature/m1-geruest`.

## What Changes

- Solution `OutlookMcp.slnx` mit `OutlookMcp.Core`, `.Outlook`, `.Server`, `.Manager`, `.Tests`, `.IntegrationTests`; gemeinsame Build-Einstellungen (C# 14, Nullable, Warnungen als Fehler, Analyzer).
- `OutlookMcp.exe --stdio`: MCP-Server über stdio, noch ohne Tools.
- Named Pipe `OutlookMcp-<SID>` zwischen Serverprozess und Manager mit der Nachricht `hello`; der Server startet den Manager bei Bedarf.
- `OutlookMcpManager.exe`: Tray-Icon, eine Instanz pro Benutzer, Fenster-Gerüst mit der Navigation der UI-Vorlage.
- Einstellungsdatei `%APPDATA%\OutlookMcp\settings.json` mit Schema-Version.
- GitHub-Actions-Workflow `build.yml` (Windows und Linux).
- Abschnitt 3 von `docs/spec.md` an das stdio-/Pipe-Modell des AzDO MCP Manager v2 angepasst.

Betroffene Abnahmekriterien (Abschnitt 9): «Build, Tests und Installer laufen in der Pipeline» (ohne Installer), Grundlage für «Claude Code findet … alle erlaubten Tools» und «Zwei Clients gleichzeitig».

Neue Pakete: MinVer 8.0.0 (Version aus Git-Tag), xunit.v3 4.0.3, Shouldly 4.3.0, Microsoft.Testing.Extensions.CodeCoverage 18.12.0, Microsoft.Extensions.TimeProvider.Testing 10.11.0 (nur Tests). Begründung in `docs/decisions/0004` und `0005`.

## Capabilities

### New Capabilities

- `mcp-server`: MCP-Server über stdio – Start, Lebensdauer, sauberes stdout, Protokollversionen, Server-Identität, Erkennung des Clients.
- `manager-link`: Verbindung zwischen Serverprozess und Manager über die benutzereigene Named Pipe, Nachrichtenformat, Start des Managers, Betrieb ohne Manager.
- `tray-manager`: Tray-Programm – eine Instanz pro Benutzer, Tray-Menü, Fenster schliessen = in den Tray, Anzeige verbundener Clients.
- `user-settings`: Einstellungsdatei im Benutzerprofil – Ort, Standardwerte, atomares Schreiben, Migration, beschädigte und neuere Dateien.

### Modified Capabilities

Keine (erster Change).

## Impact

- Neu: alle Projekte unter `src/` und `tests/`, `.github/workflows/build.yml`, `docs/architecture.md`, `docs/decisions/0001–0008`, `CLAUDE.md`, `CHANGELOG.md`.
- Geändert: `docs/spec.md` Abschnitt 3.
- Dateien im Benutzerprofil: `%APPDATA%\OutlookMcp\settings.json`, `%LOCALAPPDATA%\OutlookMcp\logs\`.
