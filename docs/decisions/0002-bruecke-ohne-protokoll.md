# 0002 – Brücke ohne Protokollwissen

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation Abschnitt 3: Die Brücke reicht stdio 1:1 an den Manager weiter und startet ihn, wenn er fehlt (max. 15 s).

## Entscheidung
- `OutlookMcp.exe` kopiert Bytes in beide Richtungen und parst kein JSON. Sie endet, sobald eine Seite schliesst.
- Der Manager wird per Shell-Execute gestartet. So erbt er die stdio-Handles der Brücke nicht; sonst sähe der MCP-Client beim Beenden nie das Stream-Ende.
- Meldungen für Menschen nur auf stderr, Exit-Code 2 wenn der Manager nicht erreichbar ist.

## Alternativen
- JSON-RPC in der Brücke lesen (z. B. um selbst Fehler zu antworten): doppelte Protokolllogik, widerspricht «1:1».
- `UseShellExecute=false`: vererbt Handles, Client hängt beim Schliessen.
