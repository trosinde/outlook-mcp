# CLAUDE.md – Outlook MCP Server v2

## Quelle der Wahrheit
- Spezifikation: https://claude.ai/artifact/ScMNFcYpcK3xncHtR9NWV9
- UI-Vorlage (8 Screens): https://claude.ai/artifact/8196XXjEWe5UGdDEyyFxtT
- Der Stand der Links gilt. `openspec/specs/` ist der übertragene Ausgangsstand; Änderungen an den Links kommen als Change herein.
- Kein Altcode als Vorlage. Abschnitt 2 der Spezifikation ist Pflicht; Abweichungen nur nach Rückfrage.

## Arbeitsweise
- Fünf Meilensteine (Spezifikation Abschnitt 11). Jeder startet als OpenSpec-Change unter `openspec/changes/<name>/` (proposal, design, tasks, Spec-Deltas).
- Code erst, wenn der Owner den Change freigegeben hat. Danach Feature-Branch, Pull Request, Stopp.
- Vor jedem PR: `openspec validate --all --strict`. Nach dem Merge: `openspec archive <change>`.
- Für alles in Core zuerst der Test, dann die Umsetzung.
- Offene Punkte der Spezifikation entscheiden und in `docs/decisions/NNNN-<titel>.md` festhalten.
- Keine Secrets, kein `bin/`, `obj/`, `publish/`, `artifacts/` im Repo.
- PRs: git push über den Alias `github-outlook-mcp`, PR und CI-Logs mit `gh` (in WSL angemeldet als trosinde).

## Bauen und testen
Windows-SDK (baut auch WPF und COM, wie im Projekt mailclassifier):
```
powershell.exe -NoProfile -Command "& \"$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe\" build OutlookMcp.slnx"
powershell.exe -NoProfile -Command "& \"$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe\" test --solution OutlookMcp.slnx"
```
WSL nur für Core (R11): `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 ~/.dotnet/dotnet test --project tests/OutlookMcp.Tests`.
**Nicht beide Toolchains im selben Klon mischen** – sie überschreiben gegenseitig `obj/`. Nach einem WSL-Build unter Windows neu bauen.

Tests: xUnit v3 auf Microsoft Testing Platform. Kategorie `Process` läuft in CI, `Outlook` (echtes Outlook) nur lokal: `--filter-not-trait "Category=Outlook"`.
Outlook-Tests (`--filter-trait "Category=Outlook"`) nur mit laufendem klassischem Outlook und nur nach erfolgreichem Build starten. Sie legen eine temporäre PST und die Kategorie «MCP Test Rot» an und entfernen beides wieder; danach prüfen, dass nichts übrig ist (Entscheidung 0012). Fragt Outlook nach Zugriff, muss der Owner «Zulassen» klicken – vorher Bescheid geben.
Adapter wählen: `OUTLOOKMCP_ADAPTER=fake` (Tests, Demo) oder `com` (Standard).
Freigaben in Prozesstests: `OUTLOOKMCP_TEST_APPROVAL=deny|timeout` (nur mit `OUTLOOKMCP_INSTANCE`, kann nie freigeben). Die Dialogtests (`ApprovalDialogTests`) bedienen den echten Dialog per UI Automation; dabei erscheint kurz ein Toast.
Der Toast registriert die EXE unter HKCU (`Software\Classes\AppUserModelId`, `CLSID`); die Tests entfernen ihre Einträge wieder (Entscheidung 0014).
**Nie Senden oder Schreiben gegen das echte Postfach des Owners testen ohne seine ausdrückliche Zustimmung und eine von ihm genannte Adresse.** Coverage lokal: `pwsh tools/coverage-gate.ps1 -Results TestResults`.
Testinstanzen setzen `OUTLOOKMCP_INSTANCE`, damit ein laufender echter Manager nie berührt wird.

## CI und Release
- `.github/workflows/build.yml` (Name aus Spezifikation 8): bei PR und Push auf `main`. Jobs: OpenSpec (Linux), Build/Test/Abdeckung/ZIP (Windows), Core-Tests (Linux, R11).
- `.github/workflows/release.yml`: Tag `vX.Y.Z` → Build, Tests, ZIP, GitHub-Release; Tags mit `-` (z. B. `v0.2.0-rc.1`) als Vorabversion. Tags nur nach Rückfrage beim Owner.
- Publish lokal wie in CI: `pwsh tools/publish.ps1 -Version 0.2.0` → `publish/OutlookMcp-0.2.0-win-x64.zip`.
- Dependabot nur für GitHub Actions; NuGet-Updates von Hand (ADR 0006).
- CI-Status: `gh pr checks <nr> --repo trosinde/outlook-mcp`, Fehler: `gh run view <id> --log-failed`.

## Struktur
| Projekt | Inhalt |
|---|---|
| `src/OutlookMcp.Core` | net10.0, keine Windows- und COM-Abhängigkeit: Namen, Pfade, Fehlercodes, MCP-Session, Brücken-Logik, Autostart-Logik, später Store-Schnittstellen und Tools |
| `src/OutlookMcp.Outlook` | COM-Adapter: late binding, STA-Dispatcher, Wachhund |
| `src/OutlookMcp.Fake` | Fake-Adapter im Speicher, nur Tests, wird nicht ausgeliefert |
| `src/OutlookMcp.Manager` | `OutlookMcpManager.exe`: WPF-Tray, Pipe-Server, Host |
| `src/OutlookMcp.Stdio` | `OutlookMcp.exe`: stdio ↔ Pipe |
| `tests/OutlookMcp.Tests` | Unit-Tests für Core |
| `tests/OutlookMcp.IntegrationTests` | Prozess-, Registry- und Outlook-Tests, nur Windows |
| `tests/Contracts` | Vertragstests für jeden Adapter, in beide Testprojekte eingebunden |

Beide EXEs landen in `artifacts/app/<Configuration>/`, wie im ausgelieferten Ordner.

## Sprache
Code, Kommentare, OpenSpec auf Englisch. `docs/` auf Deutsch. Oberfläche DE und EN aus `src/OutlookMcp.Manager/Resources/Strings*.resx`.

## Sicherheit
- Nie Mailinhalte, Betreffs oder Empfänger loggen (Ausnahme Debug, siehe Spezifikation 7). Das MCP-SDK loggt nur ab Warning.
- Nur HKCU und Benutzerprofil. Keine API, die Admin-Rechte braucht.
- Neue Pakete nur mit Begründung im PR, Versionen nur in `Directory.Packages.props`.
