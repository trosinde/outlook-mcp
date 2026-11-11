# Tasks

## 1. Build-Grundlage

- [x] 1.1 `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitattributes` anlegen; geprüft mit `dotnet build OutlookMcp.slnx -c Release` ohne Warnungen
- [x] 1.2 Solution `OutlookMcp.slnx` mit sechs Projekten; geprüft durch Build unter Windows und unter WSL (`EnableWindowsTargeting`)

## 2. Core

- [x] 2.1 Pipe-Namen und Nachrichten (`hello`, `event`, `approval_*`) mit Serialisierung als JSON-Zeile; geprüft mit `PipeNamesTests`, `IpcSerializerTests`, `IpcChannelTests`
- [x] 2.2 Einstellungen (Standardwerte, atomar, Migration, kaputte und neuere Datei) und Pfade; geprüft mit `SettingsStoreTests`, `AppPathsTests`
- [x] 2.3 MCP-Setup (Identität, `listChanged`, leere Tool-Liste); geprüft mit `McpServerTests` für fünf Protokollversionen
- [x] 2.4 Client-Erkennung aus `initialize` und `_meta`; geprüft mit `ClientSessionTests` und `McpServerTests.ClientSession_IdentifiesClient`
- [x] 2.5 Liste verbundener Clients; geprüft mit `ConnectedClientsTests`

## 3. Server `OutlookMcp.exe`

- [x] 3.1 Argumente `--stdio`, `--version`, Hilfe; stdout-Schutz; Datei-Log; geprüft mit `StdioServerTests.Version_PrintsVersionOnly`, `InvalidArguments_ExitWithCode2AndNoStdout`, `Stdout_ContainsOnlyJsonRpc_AndProcessExitsWhenStdinCloses`
- [x] 3.2 Lazy Pipe-Client und Start des Managers; geprüft manuell: Server aus Publish-Ordner startet Manager und verbindet sich (Log `Manager started from …`, `Connected to manager …`)
- [x] 3.3 `hello` nach Client-Erkennung; geprüft mit echter Claude-Code-Sitzung (Manager-Log `Server process connected: client claude-code`)

## 4. Manager `OutlookMcpManager.exe`

- [x] 4.1 Mutex pro Benutzer; geprüft: zweiter Start endet sofort mit Code 0
- [x] 4.2 Tray-Icon mit Menü, Fenster-Gerüst mit Navigation, Schliessen = Ausblenden; geprüft manuell
- [x] 4.3 Pipe-Server mit `CurrentUserOnly`; geprüft mit End-to-End-Lauf Server → Manager

## 5. Integration und CI

- [x] 5.1 Prozesstests gegen die echte EXE (Kategorie `Process`), inklusive 2026-07-28; geprüft: 77/77 Tests grün auf sauberem Klon
- [x] 5.2 `.github/workflows/build.yml` (Windows: Build, Tests, Coverage-Gate Core ≥ 80 %, Publish, ZIP; Linux: Build, Core-Tests); geprüft durch den ersten Lauf im Pull Request
- [x] 5.3 Doku: `docs/architecture.md`, `docs/decisions/0001–0009`, `docs/spec.md` Abschnitt 3, `CLAUDE.md`, `CHANGELOG.md`; geprüft durch Review im Pull Request

## Workflow follow-up

- Nach dem Merge von `feature/m1-geruest`: `openspec archive m1-geruest`, damit die Specs nach `openspec/specs/` übernommen werden.
