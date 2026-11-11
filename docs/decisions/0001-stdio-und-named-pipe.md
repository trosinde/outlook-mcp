# 0001 – stdio pro Client, Named Pipe zum Manager (Modell AzDO MCP Manager v2)

- Status: angenommen (2026-11-11, Vorgabe Thorsten Rosin)
- Ersetzt: Abschnitt 3 der Spezifikation (Brücke leitet 1:1 an den Manager weiter)

## Kontext

Die Spezifikation sah eine dünne Brücke `OutlookMcp.exe` vor, die alles an den Manager weiterreicht; COM gab es nur im Manager.
Der AzDO MCP Manager v2 nutzt ein anderes, erprobtes Modell. Beide Werkzeuge sollen gleich gebaut sein, damit sie später zusammengeführt werden können.
Ein HTTP-Transport (mit API-Key und TLS) wurde kurz erwogen und verworfen.

## Entscheidung

1. **Client ↔ Server: stdio.** Jeder MCP-Client startet `OutlookMcp.exe --stdio` als eigenen Unterprozess. Kein Dienst, kein Webserver, kein Port.
   - JSON-RPC 2.0, eine Nachricht pro Zeile. Auf stdout stehen nur MCP-Nachrichten; `Console.Out` wird beim Start nach stderr umgeleitet, das Log geht in eine Datei.
   - Unterstützt werden die Handshake-Revisionen 2024-11-05 bis 2025-11-25 (`initialize`, `notifications/initialized`, `ping`, `tools/list`, `tools/call`, `notifications/cancelled`, `notifications/tools/list_changed`) **und** die handshake-freie Revision 2026-07-28 (`server/discover`, `subscriptions/listen`, Client-Info pro Anfrage). Siehe Abschnitt «Befund».
   - Anfragen laufen parallel (SDK). Schliesst der Client stdin, beendet sich der Prozess mit Code 0.
2. **Server ↔ Manager: Named Pipe** `OutlookMcp-<User-SID>`, erstellt mit `PipeOptions.CurrentUserOnly` (kein Zugriff für andere Benutzer oder Rechner).
   - Nachrichten als JSON-Zeilen mit `type`: `hello`, `event`, `approval_request`, `approval_response`, `approval_cancel`.
   - Der Server verbindet sich erst bei Bedarf (lazy).
3. **Outlook-Zugriff im Serverprozess.** Jeder Serverprozess greift selbst per COM auf Outlook zu (eigener STA-Thread). Outlook ist ein Out-of-Process-COM-Server und verträgt mehrere Clients. Der Manager braucht COM nur für Konten-Seite und Verbindungstest.
4. **Konfiguration:** Server und Manager lesen dieselbe `%APPDATA%\OutlookMcp\settings.json`. Änderungen erkennt der Server per `FileSystemWatcher` und schickt `tools/list_changed` (Meilenstein 3).
5. **Client-Einträge** enthalten nur Programmpfad und `--stdio`, nie ein Secret.
6. **Kein HTTP-Transport in v2.0.** Nicht einbauen ohne Rückfrage.

## Befund beim Test (2026-11-11)

Claude Code 2.1.322 spricht MCP **2026-07-28**: kein `initialize`, kein `notifications/initialized`, kein `ping`. Die Client-Info steht in `_meta/io.modelcontextprotocol/clientInfo` jeder Anfrage.
Deshalb erkennt `ClientSession` den Client aus beiden Quellen. Wer den Client nur über `initialized` erkennt oder `ping` als Lebenszeichen voraussetzt, sieht aktuelle Claude-Code-Versionen nicht.

## Folgen

- Spezifikation Abschnitt 3 und die Projekttabelle sind angepasst (`OutlookMcp.Server` statt `OutlookMcp.Stdio`, siehe 0003).
- Lese-Tools funktionieren ohne laufenden Manager.
- Bei zwei Clients gibt es zwei COM-Verbindungen statt einer.
