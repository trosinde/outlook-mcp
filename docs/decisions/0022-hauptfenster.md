# 0022 – Hauptfenster des Managers ohne Einrichtungsassistent

Datum: 2026-12-10 · Status: angenommen (Change `add-main-window`, Owner-Auftrag 2026-12-10)

## Kontext
Bisher gab es nur Tray-Menü, Freigabe-Dialoge und die Seite der Ferien-Absage. Alles andere ging über `settings.json`
oder von Hand in den Client-Dateien. Die anderen MCP-Server (AzDO, SonarQube, Polarion) haben ein Hauptfenster mit
Seiten; die UI-Vorlage (Artboards 1–6, 9–11) ist seit 2026-12-10 vollständig.

## Entscheidung
- Ein Fenster mit Navigation links: Overview, Accounts, MCP clients, Tools & permissions, Log, Vacation decline,
  Settings. Schliessen versteckt das Fenster, der Server läuft weiter.
- **Kein Einrichtungsassistent** (Owner, 2026-12-10): Outlook braucht weder Server-Adresse noch Token. Beim ersten
  Start öffnet sich die Seite MCP clients mit einem Willkommensbanner und «Register Claude Code».
- Client-Einträge wie beim SonarQube-Manager: nur der Eintrag `outlook` wird geändert, vorher Sicherungskopie
  `<Datei>.outlook-mcp-backup-<Zeit>`, ungültiges JSON wird nicht angefasst. Claude Code über `claude mcp add`,
  OpenCode (WSL) nur per Snippet oder Prompt.
- «View in window» im Freigabe-Dialog (Artboard 8) macht den Dialog breit und in der Grösse änderbar und zeigt den
  ganzen Text. Der Text steht nur auf dem Bildschirm, nie im Protokoll.
- Tray: «Open manager» oben, darunter Direkteinstiege Accounts, Tools & permissions, MCP clients, Log; «Restart» vor
  «Exit». Der neue Manager startet mit `--restart` und wartet bis 30 s, bis der alte den Mutex freigibt; ohne den
  Schalter bleibt es bei «zweiter Start beendet sich».
- Neuer Schlüssel `default_account`: Absender für Tools ohne Konto. Ist das Konto ausgeblendet oder weg, gilt das
  Standardkonto von Outlook.
- Updates über Velopack aus den GitHub-Releases, beim Start und alle 6 Stunden; die portable Version aktualisiert
  sich nicht selbst.
- Testinstanzen (`OUTLOOKMCP_INSTANCE`) öffnen beim ersten Start kein Fenster, damit Dialog-Tests nicht gestört werden.

## Alternativen
- Assistent wie bei AzDO/SonarQube: unnötiger Schritt, weil nichts einzugeben ist.
- «View in window» als Sprung ins Hauptfenster: die wartende Anfrage steht dort nirgends; der ganze Text gehört zur
  Entscheidung im Dialog.
