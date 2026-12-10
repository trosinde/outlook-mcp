# 0019 – Release, Signatur und Repo-Absicherung wie die anderen MCP-Server

Datum: 2026-12-10 · Status: angenommen · ändert «Signing prepared, not required» (Spezifikation Abschnitt 8)

## Kontext
Spezifikation und ein früherer Owner-Entscheid sahen Version 1 unsigniert vor. AzDO-, SonarQube- und Polarion-MCP
signieren inzwischen mit einem eigenen selbstsignierten Zertifikat, liefern Setup, Portable-ZIP, Handbuch-PDF und
Prüfsummen aus und sichern das Repo per Skript ab. Owner-Entscheidung vom 2026-12-10: übernehmen, in einem Change.

## Entscheidung
- Eigenes Zertifikat `CN=Outlook MCP Manager` (RSA 3072, SHA-256, 3 Jahre), unabhängig von den anderen Servern,
  erzeugt von `build/Setup-Repository.ps1` (Vorlage Polarion: im Speicher, auf jedem System, nie im Zertifikatsspeicher),
  als Secrets `SIGNING_PFX_BASE64` / `SIGNING_PFX_PASSWORD`.
- Reguläre Releases müssen signiert sein; Vorabversionen (Tag mit `-`) dürfen unsigniert sein.
- Signiert werden die eigenen Binärdateien `OutlookMcpManager.exe`, `OutlookMcp.exe` und `OutlookMcp.Outlook.dll`
  sowie das Setup. `Test-ReleaseSignatures.ps1` prüft, was ausgeliefert wird.
- Release-Assets: `OutlookMcp-win-Setup.exe` (Velopack, pro Benutzer), `OutlookMcp-<v>-portable.zip`,
  `OutlookMcp-Manual-<v>.pdf`, Velopack-Updatedateien, `SHA256SUMS.txt`. Der Velopack-Installer wird damit aus
  Meilenstein 5 vorgezogen; die Update-Prüfung in der Oberfläche bleibt Teil von Meilenstein 4/5.
- CI heisst `ci.yml` mit den Jobs `Build and test (Windows)`, `OpenSpec validate`, `Core tests (Linux) and licences`.
  Pull Requests liefern kein ZIP mehr; Pakete entstehen nur im Release.
- Ruleset «main protection», Squash-only, Secret Scanning mit Push-Schutz, Dependabot-Sicherheitsupdates, private
  Schwachstellenmeldung, Actions-Token nur lesend – gesetzt und geprüft durch `Setup-Repository.ps1` /
  `Test-RepositorySetup.ps1`.
- Lizenz MIT, `SECURITY.md`, `CONTRIBUTING.md`, PR-Vorlage wie bei den anderen Servern.

## Alternativen
- Unsigniert bleiben: weniger Aufwand, aber anderer Stand als die übrigen Server und keine Manipulationsprüfung.
- Gekauftes Zertifikat: entfernt die SmartScreen-Warnung, kostet jährlich; bei Bedarf später nur Secrets tauschen.
