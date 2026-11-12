# 0010 – Verbindung zu Outlook, Wachhund, Sicherheitsdialoge

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- **Nie Outlook starten.** Vor dem Verbinden prüft der Adapter die Prozesse: kein `OUTLOOK` → `OUTLOOK_NOT_RUNNING`; nur `olk` (neues Outlook) oder kein ProgID → `NEW_OUTLOOK_UNSUPPORTED`. Erst dann `Activator.CreateInstance`, das sich an die laufende Instanz hängt.
- **Ein STA-Thread mit WPF-Dispatcher** für alle COM-Aufrufe.
- **Wiederverbinden:** Bricht die Verbindung ab (RPC_E_DISCONNECTED u. a.), wird sie verworfen und der Aufruf einmal neu versucht. Ist Outlook weg, kommt `OUTLOOK_NOT_RUNNING`; ist es wieder da, geht es ohne Neustart weiter.
- **Wachhund:** Während ein Aufruf läuft, prüft der Adapter alle 250 ms, ob OUTLOOK.EXE einen Dialog mit «Outlook» im Titel zeigt (klassisch `#32770` oder neu `NUIDialog`, beides auf dem Rechner des Owners beobachtet). Dann `SECURITY_PROMPT` sofort; ohne Antwort nach 30 s `OUTLOOK_BUSY`.
- **Verweigerter Zugriff** (`UnauthorizedAccessException`, wenn die Abfrage abgelehnt wurde oder Outlook ohne Abfrage verweigert) ist ebenfalls `SECURITY_PROMPT`.
- **Listen** über `Folder.GetTable` mit DASL-Filter und nur den nötigen Spalten; Datumsgrenzen in Outlook auf die Minute gerundet und beim Lesen sekundengenau geprüft.

## Beobachtung
Auf dem Firmenrechner des Owners stuft Outlook programmierten Zugriff zeitweise als nicht vertrauenswürdig ein, obwohl ein Virenschutz aktiv ist. Dann kommen Sicherheitsabfragen oder stille Verweigerungen. Der Hinweis «Outlook-Sicherheitsdialog möglich» der UI-Vorlage (Übersicht) ist deshalb nötig (M4).

## Folgen
Ein offener Sicherheitsdialog blockiert den STA-Thread, bis er beantwortet ist; weitere Aufrufe melden bis dahin ebenfalls `SECURITY_PROMPT`.
