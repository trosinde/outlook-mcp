# 0011 – Fehler als Tool-Ergebnis

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation 4: Fehler kommen als MCP-Fehler mit festem Code (z. B. `NOT_FOUND`).

## Entscheidung
Ein fehlgeschlagener Tool-Aufruf liefert ein normales `tools/call`-Ergebnis mit `isError: true` und `{"error":{"code","message"}}`. JSON-RPC-Fehler bleiben Protokollfehlern vorbehalten (unbekannte Methode, kaputtes JSON).

## Alternativen
JSON-RPC-Fehler mit eigenem numerischem Code: das MCP-Protokoll sieht für Ausführungsfehler `isError` vor, und viele Clients reichen Protokollfehler nicht an das Modell weiter. Der Text-Code `NOT_FOUND` wäre dann für die KI unsichtbar.
