# Spec Delta

## Purpose

Einstellungen und Rechte liegen in einer Datei im Benutzerprofil, die Manager und Serverprozesse gemeinsam lesen. Sie enthält keine Secrets.

## ADDED Requirements

### Requirement: Ort der Dateien

Einstellungen SHALL in `%APPDATA%\OutlookMcp\settings.json` liegen, das Protokoll in `%LOCALAPPDATA%\OutlookMcp\audit.db`, technische Logs in `%LOCALAPPDATA%\OutlookMcp\logs\`. Es MUST kein Pfad verwendet werden, der Admin-Rechte braucht.

#### Scenario: Pfade
- **WHEN** die Pfade für den angemeldeten Benutzer bestimmt werden
- **THEN** liegen sie unter `%APPDATA%\OutlookMcp` bzw. `%LOCALAPPDATA%\OutlookMcp`

### Requirement: Standardwerte

Fehlt die Datei, SHALL mit Standardwerten gearbeitet werden, ohne die Datei anzulegen: Freigabe-Timeout 120 s, Protokoll 30 Tage, Log-Level Information, Sprache Deutsch, «Nur lesen» aus, «Mit Windows starten» aus, «Im Infobereich starten» an.

#### Scenario: Erster Start
- **WHEN** keine Einstellungsdatei existiert
- **THEN** gelten die Standardwerte und es wird keine Datei geschrieben

### Requirement: Atomares Schreiben

Die Datei SHALL atomar geschrieben werden (neue Datei vollständig schreiben, dann ersetzen). Nach dem Speichern MUST keine temporäre Datei zurückbleiben.

#### Scenario: Zweimal speichern
- **WHEN** die Einstellungen zweimal hintereinander gespeichert werden
- **THEN** enthält der Ordner nur `settings.json` mit dem zuletzt gespeicherten Stand

### Requirement: Schema-Version und Migration

Die Datei SHALL eine Schema-Version tragen. Ältere Versionen SHALL beim Laden migriert werden. Eine neuere Version als die unterstützte MUST mit einem eigenen Fehler abgelehnt werden, ohne die Datei zu verändern.

#### Scenario: Datei ohne Schema-Version
- **WHEN** die Datei `{ "readOnly": true }` enthält
- **THEN** wird sie als aktuelle Version gelesen und «Nur lesen» ist an

#### Scenario: Datei aus neuerer Version
- **WHEN** die Datei `schemaVersion = 99` enthält
- **THEN** meldet das Laden einen Versionsfehler

### Requirement: Beschädigte Datei

Ist die Datei kein gültiges JSON, SHALL sie als `settings.json.broken-<Zeitstempel UTC>` beiseitegelegt und mit Standardwerten weitergearbeitet werden.

#### Scenario: Kaputte Datei
- **WHEN** die Datei `{ broken` enthält
- **THEN** gelten die Standardwerte und die alte Datei liegt als `settings.json.broken-<yyyyMMdd-HHmmss>` daneben
