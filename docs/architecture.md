# Architektur – Outlook MCP Server v2

Stand: Meilenstein 1 (Gerüst). Verbindlich sind `docs/spec.md` und `docs/ui/`; Abweichungen stehen in `docs/decisions/`. Verhaltensanforderungen als OpenSpec-Specs: `openspec/changes/m1-geruest/specs/` (nach Archivierung `openspec/specs/`).

## Überblick

```mermaid
flowchart LR
  CC[Claude Code] -- "stdio (JSON-RPC, 1 Nachricht/Zeile)" --> S1[OutlookMcp.exe --stdio]
  OC[OpenCode] -- stdio --> S2[OutlookMcp.exe --stdio]
  S1 -- "COM (ab M2)" --> OL[Klassisches Outlook]
  S1 -- "Named Pipe OutlookMcp-&lt;SID&gt;" --> M[OutlookMcpManager.exe<br/>Tray · WPF]
  S2 -- Named Pipe --> M
```

| Prozess | Projekt | Aufgabe |
|---|---|---|
| `OutlookMcp.exe` | `OutlookMcp.Server` | Ein Prozess pro MCP-Client. MCP über stdio, Tools, COM-Zugriff (ab M2), Pipe-Client zum Manager |
| `OutlookMcpManager.exe` | `OutlookMcp.Manager` | Eine Instanz pro Benutzer. Tray, Fenster, Pipe-Server, Freigaben und Protokoll (ab M3) |

## stdio-Server (`OutlookMcp.exe`)

- Start nur mit `--stdio` (sonst Code 2). `--version` gibt die Version aus.
- **stdout gehört dem Protokoll.** `Program.cs` leitet als Erstes `Console.Out` nach stderr um. Der SDK-Transport schreibt direkt auf das stdout-Handle. Der Host ist `Host.CreateEmptyApplicationBuilder` – ohne Konsolen-Logger. Serilog schreibt nur in `%LOCALAPPDATA%\OutlookMcp\logs\server-*.log` (`shared: true`, weil mehrere Prozesse in dieselbe Datei schreiben).
  Abgesichert durch `StdioServerTests.Stdout_ContainsOnlyJsonRpc_AndProcessExitsWhenStdinCloses`.
- **Lebensdauer:** Schliesst der Client stdin, endet die MCP-Sitzung, der Host stoppt, Exit-Code 0.
- **Parallelität:** Das SDK bearbeitet Anfragen nebenläufig. Ein Aufruf, der auf eine Freigabe wartet (M3), blockiert andere nicht.
- **Protokoll:** Das SDK verhandelt die Version. Getestet: 2024-11-05, 2025-03-26, 2025-06-18, 2025-11-25 (mit `initialize`) und 2026-07-28 (ohne Handshake; `server/discover`, `subscriptions/listen`, Client-Info in `_meta` jeder Anfrage). **Claude Code 2.1.322 verwendet 2026-07-28** – dort gibt es weder `initialize` noch `ping`.
- **Client-Erkennung:** `ClientSession` (Core) prüft jede eingehende Nachricht per SDK-Message-Filter: `initialize.params.clientInfo` oder `_meta/io.modelcontextprotocol/clientInfo`. Beim ersten Treffer feuert `Identified`; `ClientHelloService` schickt dann im Hintergrund `hello` an den Manager.

## Pipe zum Manager

- Name `OutlookMcp-<User-SID>` (`PipeNames.ForUser`), Server-Seite mit `PipeOptions.CurrentUserOnly`, Client-Seite ebenso.
- Format: eine JSON-Zeile pro Nachricht, UTF-8 ohne BOM, LF. Diskriminator `type`:

| `type` | Richtung | Inhalt | ab |
|---|---|---|---|
| `hello` | Server → Manager | Client-Name und -Version, PID, Server-Version | M1 |
| `event` | Server → Manager | Tool-Aufruf fürs Protokoll, ohne Mailtext | M3 |
| `approval_request` | Server → Manager | Tool, Client, Konto, Empfänger, Betreff, Textanfang | M3 |
| `approval_response` | Manager → Server | freigegeben ja/nein, «für diese Sitzung» | M3 |
| `approval_cancel` | Server → Manager | Aufruf abgebrochen oder Timeout | M3 |

- `ManagerLink` (Server) verbindet sich lazy. Nicht erreichbar → einmal `OutlookMcpManager.exe` aus dem eigenen Ordner starten und bis 15 s warten (Entscheidung 0002). `OUTLOOKMCP_NO_MANAGER_AUTOSTART=1` schaltet das ab.
- `PipeServerService` (Manager) nimmt beliebig viele Verbindungen an und führt `ConnectedClients`.

## Manager (`OutlookMcpManager.exe`)

- Mutex `Local\OutlookMcpManager-<SID>`: eine Instanz pro Benutzer; eine zweite beendet sich sofort.
- Generic Host im WPF-Prozess, Serilog nach `manager-*.log`.
- Tray-Icon (H.NotifyIcon): Doppelklick öffnet das Fenster, Menü «Einstellungen öffnen» und «Beenden». Fenster schliessen = verstecken (R4).
- Fluent-Theme über `ThemeMode="System"` (hell/dunkel nach Windows). Texte in `Resources/Strings.de.xaml` / `Strings.en.xaml`.
- MVVM mit CommunityToolkit.Mvvm; Code-Behind nur `InitializeComponent`.
- M1 zeigt nur die Navigation der UI-Vorlage und auf der Übersicht die verbundenen Clients. Die Seiten folgen in M4.

## Dateien im Benutzerprofil

| Was | Ort |
|---|---|
| Einstellungen | `%APPDATA%\OutlookMcp\settings.json` (Schema-Version, atomar geschrieben, kaputte Datei wird beiseitegelegt) |
| Protokoll | `%LOCALAPPDATA%\OutlookMcp\audit.db` (ab M3) |
| Technisches Log | `%LOCALAPPDATA%\OutlookMcp\logs\` (`server-*.log`, `manager-*.log`, 14 Dateien) |

## Build und Tests

- `.NET 10`, C# 14, Nullable, Warnungen als Fehler, `AnalysisLevel=latest-recommended`, Code-Stil im Build.
- `EnableWindowsTargeting=true`: Die ganze Solution kompiliert auch unter Linux/WSL; Core-Tests laufen dort (R11).
- Tests: xUnit v3 auf Microsoft.Testing.Platform, Shouldly. Kategorien `Process` (EXE starten, CI) und `Outlook` (nur lokal).
- CI: `.github/workflows/build.yml` (Windows: Build, Tests, Coverage-Gate Core ≥ 80 %, Publish, ZIP; Linux: Build und Core-Tests).
