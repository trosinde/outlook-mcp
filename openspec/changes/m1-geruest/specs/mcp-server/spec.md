# Spec Delta

## Purpose

Der Serverprozess `OutlookMcp.exe` stellt Outlook als MCP-Server über stdio bereit. Jeder MCP-Client startet seinen eigenen Prozess.

## ADDED Requirements

### Requirement: Start nur im stdio-Modus

Der Server SHALL nur mit dem Argument `--stdio` als MCP-Server laufen. Mit `--version` SHALL er die Version auf stdout ausgeben und mit Code 0 enden. Mit anderen oder fehlenden Argumenten SHALL er eine Hilfe auf stderr ausgeben, nichts auf stdout schreiben und mit Code 2 enden.

#### Scenario: Version abfragen
- **WHEN** `OutlookMcp.exe --version` gestartet wird
- **THEN** steht auf stdout genau eine SemVer-Version und der Exit-Code ist 0

#### Scenario: Falsches Argument
- **WHEN** `OutlookMcp.exe --http` oder `OutlookMcp.exe` ohne Argument gestartet wird
- **THEN** bleibt stdout leer und der Exit-Code ist 2

### Requirement: stdout nur für MCP-Nachrichten

Im stdio-Modus MUST jede Zeile auf stdout eine JSON-RPC-2.0-Nachricht sein (eine Nachricht pro Zeile). Diagnosen MUST nach stderr oder in die Log-Datei gehen.

#### Scenario: Handshake über stdio
- **WHEN** ein Client `initialize`, `notifications/initialized`, `ping` und `tools/list` sendet
- **THEN** antwortet der Server mit genau drei Zeilen, jede ein gültiges JSON-RPC-2.0-Objekt mit der passenden `id`

### Requirement: Lebensdauer an stdin gebunden

Schliesst der Client stdin, SHALL sich der Prozess ohne weitere Ausgabe auf stdout und mit Exit-Code 0 beenden.

#### Scenario: Client beendet die Sitzung
- **WHEN** der Client nach den Antworten stdin schliesst
- **THEN** endet der Prozess innerhalb von 10 s mit Code 0 und schreibt nichts mehr auf stdout

### Requirement: Unterstützte Protokollversionen

Der Server SHALL die MCP-Revisionen 2024-11-05, 2025-03-26, 2025-06-18 und 2025-11-25 mit `initialize`-Handshake sowie die handshake-freie Revision 2026-07-28 unterstützen. `ping` SHALL in allen Revisionen mit Handshake beantwortet werden.

#### Scenario: Revision mit Handshake
- **WHEN** ein Client mit Protokollversion 2025-06-18 initialisiert
- **THEN** ist 2025-06-18 die ausgehandelte Version und `ping` wird beantwortet

#### Scenario: Handshake-freie Revision
- **WHEN** ein Client mit 2026-07-28 ohne `initialize` direkt `tools/list` aufruft
- **THEN** antwortet der Server mit der Tool-Liste

### Requirement: Server-Identität und Fähigkeiten

Der Server SHALL sich mit dem Namen `outlook`, dem Titel «Outlook MCP Server» und der Version aus dem Git-Tag melden. Er SHALL Tools mit `listChanged = true` anbieten, weil sich die Tool-Liste mit Rechten ändert.

#### Scenario: Identität im Handshake
- **WHEN** ein Client initialisiert
- **THEN** enthält die Antwort `serverInfo.name = "outlook"` und `capabilities.tools.listChanged = true`

### Requirement: Tool-Liste in Meilenstein 1 leer

Bis zur Umsetzung der Tools (ab Meilenstein 2) SHALL `tools/list` eine leere Liste liefern.

#### Scenario: Leere Tool-Liste
- **WHEN** ein Client `tools/list` aufruft
- **THEN** ist die Liste leer

### Requirement: Erkennung des Clients

Der Server SHALL den MCP-Client aus der ersten Nachricht erkennen, die ihn benennt: `initialize.params.clientInfo` oder `_meta/io.modelcontextprotocol/clientInfo` einer Anfrage. Der Client wird pro Prozess genau einmal erkannt; spätere Angaben ändern ihn nicht.

#### Scenario: Claude Code mit 2026-07-28
- **WHEN** Claude Code `tools/list` mit `clientInfo.name = "claude-code"` in `_meta` sendet
- **THEN** ist der Client als `claude-code` erkannt

#### Scenario: Client mit initialize
- **WHEN** ein Client `initialize` mit `clientInfo.name = "opencode"` sendet
- **THEN** ist der Client als `opencode` erkannt
