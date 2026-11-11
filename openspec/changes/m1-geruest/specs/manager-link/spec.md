# Spec Delta

## Purpose

Serverprozesse und der Tray-Manager tauschen über eine Named Pipe des angemeldeten Benutzers Anmeldungen, Protokoll-Ereignisse und Freigaben aus.

## ADDED Requirements

### Requirement: Pipe nur für den eigenen Benutzer

Die Pipe SHALL `OutlookMcp-<User-SID>` heissen und MUST auf den aktuellen Benutzer beschränkt sein. Andere Benutzer und andere Rechner MUST keinen Zugriff haben. Eine ungültige SID MUST abgelehnt werden.

#### Scenario: Pipe-Name
- **WHEN** der Benutzer die SID `S-1-5-21-1-2-3-512` hat
- **THEN** heisst die Pipe `OutlookMcp-S-1-5-21-1-2-3-512`

#### Scenario: Ungültige SID
- **WHEN** als SID `..\pipe\other` übergeben wird
- **THEN** wird kein Pipe-Name gebildet

### Requirement: Nachrichtenformat

Jede Nachricht SHALL ein JSON-Objekt auf einer eigenen Zeile sein (UTF-8 ohne BOM, Zeilenende LF) mit dem Feld `type`: `hello`, `event`, `approval_request`, `approval_response` oder `approval_cancel`. Leere Zeilen SHALL übersprungen werden. Unbekannte Typen und ungültiges JSON MUST als Formatfehler gemeldet werden.

#### Scenario: Unbekannter Typ
- **WHEN** die Zeile `{"type":"unknown"}` gelesen wird
- **THEN** wird ein Formatfehler gemeldet

### Requirement: Anmeldung beim Manager

Sobald der Client erkannt ist, SHALL der Serverprozess dem Manager `hello` mit Client-Name, Client-Version, Prozess-ID und Server-Version senden, ohne den Client warten zu lassen.

#### Scenario: Claude Code erscheint im Manager
- **WHEN** eine Claude-Code-Sitzung den Server startet und der Manager läuft
- **THEN** führt der Manager einen verbundenen Client `claude-code` mit der Prozess-ID des Serverprozesses

### Requirement: Start des Managers

Ist der Manager nicht erreichbar, SHALL der Serverprozess einmal pro Prozess `OutlookMcpManager.exe` aus seinem eigenen Ordner starten und höchstens 15 s auf die Pipe warten. Mit `OUTLOOKMCP_NO_MANAGER_AUTOSTART=1` SHALL kein Start erfolgen.

#### Scenario: Manager läuft nicht
- **WHEN** der Server aus einem Ordner gestartet wird, der auch `OutlookMcpManager.exe` enthält, und kein Manager läuft
- **THEN** läuft danach der Manager und der Server ist mit ihm verbunden

### Requirement: Betrieb ohne Manager

Bleibt der Manager unerreichbar, SHALL der Serverprozess weiterlaufen und MCP-Anfragen beantworten.

#### Scenario: Kein Manager vorhanden
- **WHEN** der Manager weder läuft noch gestartet werden kann
- **THEN** beantwortet der Server `tools/list` trotzdem
