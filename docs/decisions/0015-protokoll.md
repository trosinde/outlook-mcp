# 0015 – Protokoll in SQLite

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- `%LOCALAPPDATA%\OutlookMcp\audit.db`, eine Tabelle `calls`: Zeit (UTC), Client (Name aus `initialize`), Tool, Parameter, Ergebnis (`ok` oder Fehlercode), Freigabe (`Policy`, `User`, `Session`, `DeniedByPolicy`, `DeniedByUser`, `TimedOut`), Dauer.
- Parameter ohne Mailtext: `body` und `message` werden durch «(not logged)» ersetzt, Empfängerlisten durch ihre Anzahl. Der Betreff bleibt (UI-Vorlage Screen 5 zeigt ihn).
- Auch lesende Aufrufe werden protokolliert.
- Aufbewahrung Standard 30 Tage, stündlich geprüft. Ein Fehler beim Schreiben bricht den Aufruf nicht ab, er wird geloggt.
- Das Protokoll liegt in Core (Microsoft.Data.Sqlite läuft auch unter Linux, R11).

## Alternativen
JSON-Zeilen-Datei: einfacher, aber Filtern und Blättern für die Seite «Protokoll» (M4) wäre mühsam.
