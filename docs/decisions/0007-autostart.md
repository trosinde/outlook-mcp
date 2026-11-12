# 0007 – Autostart

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation Abschnitt 7: Autostart über `HKCU\…\Run`, nur wenn gewählt. Abschnitt 8: Die ZIP-Variante nutzt den tatsächlichen Ordner der EXE. Owner-Wunsch vom 2026-11-12: autostartfähig schon in Meilenstein 1.

## Entscheidung
- Wert `OutlookMcpManager` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Inhalt `"<Pfad>\OutlookMcpManager.exe" --autostart`.
- Die Registry ist die einzige Wahrheit; nichts davon steht in settings.json.
- «An» gilt nur, wenn der Eintrag genau diese EXE startet. Zeigt er auf einen anderen Ordner (verschobenes ZIP), gilt er als «aus»; Einschalten überschreibt ihn. Den Hinweis auf der Übersicht liefert M4.
- Standard: aus. Schalter im Tray-Menü «Mit Windows starten»; in M4 zusätzlich auf der Seite Einstellungen.
- Mit `--autostart` öffnet der Manager kein Fenster.

## Alternativen
- Merker in settings.json: zwei Quellen, die auseinanderlaufen können.
- Geplante Aufgabe: mehr Rechte- und Richtlinienprobleme in Firmenumgebungen, für «beim Anmelden starten» kein Vorteil.
