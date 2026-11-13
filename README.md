# Outlook MCP Server v2

Windows-Tray-Programm, das MCP-Clients (Claude Code, Claude Desktop, OpenCode, VS Code) kontrollierten Zugriff auf das klassische Outlook gibt. Läuft ohne Admin-Rechte, Daten bleiben lokal.

**Stand: Meilenstein 3.** Alle 24 Tools (`docs/tools.md`) mit Rechten, Freigabe per Dialog und Toast, «Nur lesen» und Protokoll. Das Fenster mit allen Seiten folgt in Meilenstein 4.

## Vorgaben
- Spezifikation: https://claude.ai/artifact/ScMNFcYpcK3xncHtR9NWV9
- UI-Vorlage: https://claude.ai/artifact/8196XXjEWe5UGdDEyyFxtT
- Übertragener Stand: [`openspec/specs/`](openspec/specs/) · Architektur: [`docs/architecture.md`](docs/architecture.md) · Entscheidungen: [`docs/decisions/`](docs/decisions/)

## Ausprobieren
1. ZIP aus dem letzten Lauf von *Actions › build* laden und in einen beliebigen Ordner entpacken.
2. Bei Claude Code eintragen (Pfad anpassen):
   ```
   claude mcp add outlook --scope user -- "C:\Pfad\zum\Ordner\OutlookMcp.exe"
   ```
3. Klassisches Outlook starten, dann Claude Code. `/mcp` zeigt «outlook» mit 8 Tools. Im Infobereich erscheint der Manager (blauer Umschlag mit grünem Punkt).
4. Rechtsklick auf das Tray-Icon: «Mit Windows starten» an/aus, «Beenden».

## Release
Ein Tag `vX.Y.Z` erzeugt über `.github/workflows/release.yml` ein GitHub-Release mit dem ZIP (ab Meilenstein 5 zusätzlich mit Installer). Tags mit Bindestrich, z. B. `v0.2.0-rc.1`, werden als Vorabversion veröffentlicht.

## Entwickeln
Siehe [`CLAUDE.md`](CLAUDE.md). Kurz: `dotnet build OutlookMcp.slnx` und `dotnet test --solution OutlookMcp.slnx` mit dem .NET-10-SDK unter Windows.
