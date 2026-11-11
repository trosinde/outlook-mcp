# Outlook MCP Server v2 – Hinweise für Claude Code

## Verbindlich

- `docs/spec.md` (Spezifikation) und `docs/ui/` (UI-Vorlage) sind die einzigen Vorgaben. Es gibt keinen Altcode als Vorlage; das Repo `mcp_outlook` nicht lesen.
- Abschnitt 2 der Spezifikation (R1–R12) ist Pflicht. Abweichungen nur nach Rückfrage.
- Offene Punkte selbst entscheiden und als `docs/decisions/NNNN-<titel>.md` festhalten (eine Datei pro Entscheidung).
- Architektur: `docs/architecture.md`. Kurz: stdio-Server pro Client (`OutlookMcp.exe --stdio`), Named Pipe `OutlookMcp-<SID>` zum Tray-Manager, kein HTTP.

## Arbeitsweise

- Feature-Branch, kleine Commits, Merge nur per Pull Request. Pro Meilenstein: Plan → OK → Umsetzung → PR → Stopp.
- In `OutlookMcp.Core`: erst der Test, dann der Code.
- Keine API und kein Pfad, die Admin-Rechte brauchen (kein HKLM, kein EventLog, kein Dienst, kein Program Files).
- Keine Secrets, kein `bin/`, `obj/`, `publish/`, `TestResults/` im Repo.
- Mailinhalte, Betreffs und Empfänger nie ins Log (ausser Log-Level Debug).
- **Nie auf stdout schreiben** im Server. stdout gehört dem MCP-Protokoll.
- Neue NuGet-Pakete nur mit Begründung im PR; Versionen zentral in `Directory.Packages.props`.

## Bauen und testen

Windows (PowerShell, im Repo-Ordner):

```powershell
dotnet build OutlookMcp.slnx -c Release
dotnet test --solution OutlookMcp.slnx -c Release --filter-not-trait "Category=Outlook"
```

Aus WSL das Windows-SDK aufrufen: `"/mnt/c/Users/<user>/AppData/Local/Microsoft/dotnet/dotnet.exe" …` (benutzerweit installiert, nicht im PATH).
Unter WSL/Linux nur Core: `dotnet test --project tests/OutlookMcp.Tests/OutlookMcp.Tests.csproj` (ohne libicu: `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`).

Tests, die die EXE starten, setzen `OUTLOOKMCP_NO_MANAGER_AUTOSTART=1`.

## Konventionen

- Code und Bezeichner Englisch, Doku und UI-Texte Deutsch (UI zusätzlich Englisch).
- UI-Texte nur aus `src/OutlookMcp.Manager/Resources/Strings.*.xaml`.
- MVVM mit CommunityToolkit.Mvvm, keine Logik im Code-Behind.
- Logging über `[LoggerMessage]`-Methoden.
