# 0007 – Ergänzungen zur UI-Vorlage

- Status: angenommen (2026-11-11)

## Entscheidung

1. **Tools & Rechte:** Rechte werden intern pro Tool gespeichert. Das Fenster zeigt die Gruppen wie in der Vorlage; jede Gruppe lässt sich aufklappen, um einzelne Tools abweichend zu setzen. Gruppenwert = Wert aller Tools der Gruppe; weicht eines ab, zeigt die Gruppe «gemischt».
2. **MCP-Clients:** zusätzliche Karte «Claude Code (WSL)». Eintrag in `~/.claude.json` der WSL-Distribution mit Pfad `/mnt/c/…/OutlookMcp.exe --stdio`.
3. **Autostart:** «Mit Windows starten» ist standardmässig aus (Spezifikation: «nur wenn gewählt»). Der Erststart bietet es an. Die Vorlage zeigt den Schalter an; Daten dort sind Platzhalter.
