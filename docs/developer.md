# Architektur

Stand Meilenstein 3. Grundlage: Spezifikation Abschnitte 3 und 5.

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
        TR --> AH[AdapterHost]
        AH -- lädt nach Name --> A[OutlookMcp.Outlook.dll · COM]
        T[Tray]
        L[Serilog-Datei-Log]
    end
    A -- STA-Thread --> O[(Outlook klassisch)]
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
    Outlook[OutlookMcp.Outlook · COM] --> Core
    Fake[OutlookMcp.Fake · nur Tests] --> Core
    Manager[OutlookMcp.Manager · WPF] --> Core
    Manager -. lädt zur Laufzeit .-> Outlook
    Manager -. lädt zur Laufzeit, nur Tests .-> Fake
    Stdio[OutlookMcp.Stdio · Konsole] --> Core
    Tests[OutlookMcp.Tests · net10.0] --> Core
    IT[OutlookMcp.IntegrationTests · Windows] --> Manager
    IT -. baut .-> Stdio
```

Manager und Core kennen den Adapter nicht direkt (Spezifikation Abschnitt 3). Der `AdapterHost` lädt `OutlookMcp.<Name>.dll` aus dem eigenen Ordner, sucht die `IOutlookAdapterFactory` und veröffentlicht nur die Tools, deren Fähigkeit der Adapter meldet (Entscheidung 0009).

## Prüfstelle für jeden Aufruf

```mermaid
flowchart LR
    C[tools/call] --> G[GatedTool → ToolGate]
    G --> P{Recht}
    P -- gesperrt --> D1[DENIED_BY_POLICY]
    P -- nachfragen --> A[Dialog + Toast]
    A -- abgelehnt / 120 s --> D2[DENIED_BY_USER]
    A -- freigegeben --> X[Tool → Store]
    P -- erlaubt / Sitzung --> X
    X --> R[Ergebnis]
    D1 --> L[(audit.db)]
    D2 --> L
    R --> L
```

Gesperrte und (bei «Nur lesen») ändernde Tools stehen gar nicht erst in `tools/list`. Jede Änderung der Einstellungen veröffentlicht die Liste neu, die Clients bekommen `list_changed` (Entscheidung 0013).

| Was | Ort |
|---|---|
| Einstellungen | `%APPDATA%\OutlookMcp\settings.json` (Entscheidung 0016) |
| Protokoll | `%LOCALAPPDATA%\OutlookMcp\audit.db` (Entscheidung 0015) |

## Outlook-Anbindung (COM)

```mermaid
sequenceDiagram
    participant T as Tool (Core)
    participant C as OutlookConnection
    participant S as STA-Thread
    participant O as Outlook
    T->>C: RunAsync(Arbeit)
    C->>S: Dispatcher.InvokeAsync
    S->>S: läuft OUTLOOK? sonst OUTLOOK_NOT_RUNNING / NEW_OUTLOOK_UNSUPPORTED
    S->>O: Table / Restrict / GetItemFromID
    loop alle 250 ms bis Antwort
        C->>C: Sicherheitsdialog sichtbar? → SECURITY_PROMPT
        C->>C: > 30 s? → OUTLOOK_BUSY
    end
    O-->>S: Daten
    S-->>T: neutrale Modelle (keine COM-Typen)
```

Verbindung verloren → einmal neu verbinden; ist Outlook weg, `OUTLOOK_NOT_RUNNING`, sonst geht es ohne Neustart weiter (Entscheidung 0010).

## Orte

| Was | Ort |
|---|---|
| Einstellungen | `%APPDATA%\OutlookMcp\settings.json` |
| Protokoll | `%LOCALAPPDATA%\OutlookMcp\audit.db` |
| Toast-Registrierung | `HKCU\Software\Classes\AppUserModelId\<Pfad>`, `HKCU\Software\Classes\CLSID\{…}` |
| Technisches Log | `%LOCALAPPDATA%\OutlookMcp\logs\manager-JJJJMMTT.log`, 14 Dateien |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `OutlookMcpManager` |

Mit `OUTLOOKMCP_INSTANCE=<name>` bekommen Pipe, Mutex und Ordner den Zusatz `<name>` (nur für Tests).
