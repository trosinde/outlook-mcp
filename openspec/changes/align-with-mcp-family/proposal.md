## Why

The other MCP servers of the owner (trosinde/AzDO-mcp, trosinde/SonarQube-mcp, trosinde/polarion-mcp) share one
concept for language, release, signing, documentation and repository protection. Outlook MCP was started earlier and
differs: German/English UI and German docs, an unsigned ZIP as the only package, no manual, no licence and an
unprotected `main` branch (no ruleset, merge commits allowed, no secret scanning). The owner decided on 2026-12-10 to
align it in one change: English only, own signing certificate, everything else as in the other servers.

## What Changes

- **English only** (decision 0018): UI resources, manual, README, developer guide, CLAUDE.md, CHANGELOG. The
  language setting DE/EN is dropped. Decisions in `docs/decisions/` stay German.
- **Release like SonarQube MCP** (decision 0019): `build/Build-Release.ps1` publishes self-contained, signs
  `OutlookMcpManager.exe`, `OutlookMcp.exe` and `OutlookMcp.Outlook.dll`, builds the Velopack per-user setup
  `OutlookMcp-win-Setup.exe` (pulled forward from milestone 5), the portable zip, the manual PDF and `SHA256SUMS.txt`;
  `build/Test-ReleaseSignatures.ps1` verifies what ships; `signing-test.yml` proves that tampering is detected.
  **BREAKING** for the spec: "Signing prepared, not required" is replaced by "Signed releases".
- **CI like the other servers**: `build.yml` becomes `ci.yml` with the checks `Build and test (Windows)`,
  `OpenSpec validate` and `Core tests (Linux) and licences`; coverage gate and licence check stay/added. Pull requests
  no longer build a zip.
- **Repository setup by script** (new capability `repository-setup`, scripts from Polarion MCP): settings, security
  features, Actions settings, ruleset "main protection", own certificate `CN=Outlook MCP Manager` as secrets; audit
  with `build/Test-RepositorySetup.ps1`.
- **Data folder apart from the install folder** (decision 0020): audit log and technical log move to
  `%LOCALAPPDATA%\OutlookMcpData`, because Velopack deletes `%LOCALAPPDATA%\OutlookMcp` on uninstall; existing data
  is moved once. The uninstall hook removes the autostart entry of the installed copy.
- **Repository files**: MIT `LICENSE`, `SECURITY.md`, `CONTRIBUTING.md`, PR template, grouped Dependabot updates.
- **User manual** in `docs/manual/` (installation, Manager, tools, settings and privacy, troubleshooting).

## Capabilities

### New Capabilities
- `repository-setup`: desired GitHub repository state, applied and audited by script.

### Modified Capabilities
- `deployment`: signed releases, release assets, CI names, manual, licence check, install and data folders.
- `ui`: English only, no language setting.
- `audit-logging`: audit and technical log in `%LOCALAPPDATA%\OutlookMcpData`.

## Impact

- Code: `ProductInfo`, `AppPaths`, new `LegacyDataMigration`, `AutostartManager.DisableIfPointsTo` (Core, with
  tests); Velopack hooks in the Manager's `Program.cs`; resources English only.
- New package `Velopack` 1.2.161 (Manager only, MIT; same version as the other servers and the `vpk` tool).
- Build: `build/` replaces `tools/publish.ps1`; `dotnet-tools.json` pins `vpk`.
- GitHub: the owner runs `build/Setup-Repository.ps1` once after the merge; it creates the certificate and secrets.
  Until then regular releases fail on purpose (no certificate); prereleases still work.

## Out of scope

- Settings window, update check in the UI, screenshots for the manual (milestone 4; the screenshot tool of the other
  servers needs the window).
- Renaming the remaining German page names in the `ui` spec (Übersicht, Konten, …); done with milestone 4.
- Moving `settings.json` out of `%APPDATA%`.

## Acceptance criteria (spec section 9)

Contributes to: installation without admin rights, clean uninstall, ZIP variant, CI pipeline, versioning.
