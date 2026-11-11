# 0002 – Verhalten, wenn der Manager nicht läuft

- Status: angenommen (2026-11-11)

## Kontext

Spezifikation: «Läuft der Manager nicht, startet die Brücke ihn selbst und wartet höchstens 15 s.» Das AzDO-Modell arbeitet ohne Manager einfach weiter und lehnt Freigaben ab (fail closed).

## Entscheidung

- Braucht der Server den Manager (erstmals nach der Client-Erkennung für `hello`), prüft er die Pipe 300 ms lang.
- Ist der Manager nicht erreichbar, startet der Server **einmal pro Prozess** `OutlookMcpManager.exe` aus seinem eigenen Ordner (`AppContext.BaseDirectory`, gilt auch für die ZIP-Variante) und wartet höchstens 15 s auf die Pipe.
- Gelingt das nicht, läuft der Server ohne Manager weiter:
  - Lesende Tools und Tools auf «Erlaubt» funktionieren.
  - Tools auf «Nachfragen» werden mit `DENIED_BY_USER` abgelehnt (fail closed, Meilenstein 3).
  - Das Audit schreibt der Server dann selbst nach `audit.db` (SQLite im WAL-Modus, mehrere Schreiber), damit kein Aufruf verloren geht (Meilenstein 3).
- `OUTLOOKMCP_NO_MANAGER_AUTOSTART=1` unterdrückt den Startversuch (Tests, CI).

## Offen

Der Manager wird als Kindprozess des Servers gestartet (`UseShellExecute`). Beendet ein Client den ganzen Prozessbaum (Job Object), könnte das den Manager mitnehmen. Wird in Meilenstein 4 geprüft; Ausweg wäre ein Start über den Explorer oder per `CreateProcess` ohne Job-Vererbung.
