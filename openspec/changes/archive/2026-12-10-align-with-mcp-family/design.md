## Context

Template repositories: SonarQube MCP for release, manual and signing test; Polarion MCP for the repository setup
scripts (newest version, certificate built in memory on any OS). Outlook differs from both in three ways: three own
binaries instead of two (the COM adapter DLL is loaded by name and must be signed too), `dotnet test` on Microsoft
Testing Platform with trait filters instead of `dotnet run` test executables, and an existing prerelease
(`v0.2.0-rc.1`) whose users have data in `%LOCALAPPDATA%\OutlookMcp`.

## Goals / Non-Goals

Goals: same check names, same release assets, same repository state, same language as the other servers.
Non-goals: new features, the settings window, in-app updates.

## Decisions

### D1 English only (decision 0018)
The English resource file becomes the neutral one; no satellite assemblies. Alternative: keep DE/EN – rejected by the
owner, double maintenance.

### D2 Signed releases with an own certificate (decision 0019)
`Build-Release.ps1` imports the PFX for the build only and signs by thumbprint; the password stays a SecureString.
Own binaries are `OutlookMcpManager.exe`, `OutlookMcp.exe` and `OutlookMcp.Outlook.dll`. Regular releases fail without
the secret; prereleases may be unsigned. Alternative: stay unsigned – rejected by the owner; bought certificate –
possible later by replacing the secrets.

### D3 Velopack now, update UI later
The setup is needed for a signed release like the others, so it is pulled forward from milestone 5. Hooks: nothing on
install (autostart only when chosen), on uninstall remove the autostart entry only if it points to the installed EXE.
Alternative: only the zip until milestone 5 – the release would differ from the other servers.

### D4 Data folder `OutlookMcpData` (decision 0020)
Velopack's install root `%LOCALAPPDATA%\OutlookMcp` would contain `audit.db`. The other servers use `<Name>Data`;
Outlook follows. Settings stay in roaming `%APPDATA%\OutlookMcp`. A one-time migration moves `audit.db*` and `logs\`
before logging starts; it never overwrites. Alternative: packId `OutlookMcpManager` – no migration but a different
scheme.

### D5 CI keeps the coverage gate and builds the manual HTML
Same job names as the other servers (required checks). Outlook-specific steps stay inside them: coverage gate for
Core, `--filter-not-trait "Category=Outlook"`, and the manual HTML is built so a broken chapter link fails the PR.

### D6 Repository setup from Polarion
`Setup-Repository.ps1`, `RepositoryState.ps1`, `Test-RepositorySetup.ps1` with repository and certificate names
changed only. Runs with the owner's `gh` login; secrets only via stdin.

## Risks / Trade-offs

- No local .NET in the authoring environment → the Windows CI run is the first build. Mitigation: small code changes,
  tests first, CI must be green before merge.
- `Build-Manual.ps1` needs Edge on the runner (present on `windows-latest`).
- Self-signed certificate → SmartScreen still warns; documented in the manual.
