# 0023 – Update-Standard der MCP-Familie

Datum: 2026-12-15 · Status: angenommen (Change `align-updates`, Owner-Auftrag 2026-12-15)

## Kontext
Alle sieben MCP-Server sollen Updates gleich finden, anbieten und installieren; Vorlage ist Polarion MCP. Outlook MCP
prüfte schon beim Start und alle 6 Stunden, installierte aber nach einem Klick auf «Install update» ohne Rückfrage und
bot einer Vorabversion keine neueren Vorabversionen an.

## Entscheidung
- «Install update» (Fusszeile und Settings) fragt zuerst mit Ja/Nein und nennt neue und installierte Version. Bei Nein
  wird nichts heruntergeladen.
- Eine Vorabversion (Version mit `-`) folgt Vorabversionen, eine normale Installation nur normalen Releases.
- Laufende Server-Instanzen (`OutlookMcp.exe`, Brücke aus dem Installationsordner) beendet Velopack vor dem Tausch;
  eine eigene Pipe-Nachricht dafür braucht es nicht. Der Manager startet danach ohne Fenster im Tray.
- Der Knopf «Install update» bleibt in der Fusszeile (statt eines Links auf den Versionstext); Verhalten wie bei den
  anderen Servern.
