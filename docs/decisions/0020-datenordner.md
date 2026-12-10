# 0020 – Datenordner getrennt vom Programmordner

Datum: 2026-12-10 · Status: angenommen · ergänzt [0015](0015-protokoll.md)

## Kontext
Velopack installiert nach `%LOCALAPPDATA%\<packId>` und löscht diesen Ordner bei der Deinstallation. Mit der packId
`OutlookMcp` wäre das derselbe Ordner wie das Protokoll (`audit.db`) und das technische Log. Die Spezifikation verlangt,
dass Einstellungen und Protokoll die Deinstallation überleben.

## Entscheidung
- Wie bei den anderen Servern: `%LOCALAPPDATA%\OutlookMcp\` ist der Programmordner, `%LOCALAPPDATA%\OutlookMcpData\`
  enthält `audit.db` und `logs\`.
- `settings.json` bleibt in `%APPDATA%\OutlookMcp\` (Roaming, von Velopack nicht berührt).
- Der Manager verschiebt beim Start einmalig `audit.db` (mit `-wal`/`-shm`) und `logs\` aus dem alten Ordner
  (Stand 0.2.0-rc.1), wenn im neuen Ordner noch nichts liegt. Vorhandene Daten werden nie überschrieben.
- Bei der Deinstallation entfernt der Velopack-Hook den Autostart-Eintrag, aber nur, wenn er auf die installierte EXE
  zeigt; der Eintrag einer Portable-Kopie bleibt.

## Alternativen
- packId `OutlookMcpManager`, Datenordner unverändert: keine Migration, aber anderes Schema als bei den übrigen Servern.
- Alles nach `%LOCALAPPDATA%\OutlookMcpData` inklusive Einstellungen: ändert Spezifikation Abschnitt 7 ohne Nutzen.
