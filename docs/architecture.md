# Architektur

Stand Meilenstein 1. Grundlage: Spezifikation Abschnitt 3.

## Prozesse

```mermaid
flowchart LR
    subgraph Clients
        CC[Claude Code]
        OC[OpenCode]
    end
    CC -- stdio --> B1[OutlookMcp.exe]
    OC -- stdio --> B2[OutlookMcp.exe]
    B1 -- "Named Pipe OutlookMcp.&lt;SID&gt;" --> M
    B2 -- "Named Pipe" --> M
    subgraph M[OutlookMcpManager.exe · eine Instanz pro Benutzer]
        PS[PipeServer] --> S[McpSession je Verbindung]
        S --> TR[ToolRegistry · gemeinsam]
        T[Tray]
        L[Serilog-Datei-Log]
    end
    M -. ab M2 .-> O[(Outlook klassisch · COM)]
```

- **OutlookMcp.exe** (Konsole): kopiert Bytes zwischen stdio und Pipe, liest das Protokoll nicht (Entscheidung 0002). Läuft kein Manager, startet sie `OutlookMcpManager.exe` aus dem eigenen Ordner und wartet höchstens 15 s (`ManagerConnector`). Meldungen nur auf stderr.
- **OutlookMcpManager.exe** (WPF, ohne Konsole): Mutex `Local\OutlookMcpManager.<SID>` verhindert eine zweite Instanz. Der `PipeServer` nimmt beliebig viele Verbindungen an, jede wird eine eigene MCP-Session. Alle Sessions teilen sich eine `ToolRegistry`; Änderungen daran schicken das SDK automatisch als `notifications/tools/list_changed` an alle Clients.
- **Pipe**: `OutlookMcp.<SID>`, ACL nur für die eigene SID, NETWORK verweigert. Die Brücke verbindet mit `CurrentUserOnly` und lehnt eine Pipe ab, die einem anderen Benutzer gehört (Entscheidung 0003).

## Ablauf beim ersten Aufruf

```mermaid
sequenceDiagram
    participant C as MCP-Client
    participant B as OutlookMcp.exe
    participant M as OutlookMcpManager.exe
    C->>B: startet (stdio)
    B->>M: Pipe verbinden (500 ms)
    alt Manager läuft nicht
        B->>M: Prozess starten (--from-bridge)
        loop bis 15 s
            B->>M: Pipe verbinden
        end
    end
    C->>B: initialize
    B->>M: Bytes 1:1
    M-->>B: serverInfo "outlook", tools.listChanged
    B-->>C: Bytes 1:1
```

## Projekte und Abhängigkeiten

```mermaid
flowchart TD
    Core[OutlookMcp.Core · net10.0]
    Outlook[OutlookMcp.Outlook · COM, ab M2] --> Core
    Manager[OutlookMcp.Manager · WPF] --> Core
    Stdio[OutlookMcp.Stdio · Konsole] --> Core
    Tests[OutlookMcp.Tests · net10.0] --> Core
    IT[OutlookMcp.IntegrationTests · Windows] --> Manager
    IT -. baut .-> Stdio
```

Manager und Core kennen den Adapter nicht direkt (Spezifikation Abschnitt 3); wie der COM-Adapter in M2 geladen wird, entscheidet der M2-Change.

## Orte

| Was | Ort |
|---|---|
| Einstellungen (ab M3) | `%APPDATA%\OutlookMcp\settings.json` |
| Protokoll (ab M3) | `%LOCALAPPDATA%\OutlookMcp\audit.db` |
| Technisches Log | `%LOCALAPPDATA%\OutlookMcp\logs\manager-JJJJMMTT.log`, 14 Dateien |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `OutlookMcpManager` |

Mit `OUTLOOKMCP_INSTANCE=<name>` bekommen Pipe, Mutex und Ordner den Zusatz `<name>` (nur für Tests).
