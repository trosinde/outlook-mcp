## 1. Repository files and CI

- [x] 1.1 `LICENSE` (MIT), `SECURITY.md`, `CONTRIBUTING.md`, `.github/pull_request_template.md`, grouped Dependabot
- [x] 1.2 `ci.yml` with `Build and test (Windows)`, `OpenSpec validate`, `Core tests (Linux) and licences`; remove `build.yml`
- [x] 1.3 `build/check-licenses.py`; move `coverage-gate.ps1` to `build/`
- [x] 1.4 Verify: CI green on the pull request (#9)

## 2. Repository setup

- [x] 2.1 `build/Setup-Repository.ps1`, `RepositoryState.ps1`, `Test-RepositorySetup.ps1` for trosinde/outlook-mcp
- [x] 2.2 Applying the setup is split off as a local owner step: Claude Code command `/setup-repository`
      (`.claude/commands/setup-repository.md`; needs the owner's `gh` login with admin rights). It runs the scripts,
      audits, and commits `build/signing/OutlookMcp.cer` with the thumbprint in `SECURITY.md` through its own PR.

## 3. Data folder and installer hooks (Core: tests first)

- [x] 3.1 Tests: `AppPathsTests` (data folder `OutlookMcpData`, not the install folder), `LegacyDataMigrationTests`,
      `AutostartManagerTests` (uninstall keeps foreign entries)
- [x] 3.2 `ProductInfo`, `AppPaths`, `LegacyDataMigration`, `AutostartManager.DisableIfPointsTo`
- [x] 3.3 Manager: Velopack hooks first in `Main`, migration before logging; package `Velopack` 1.2.161

## 4. Release

- [x] 4.1 `build/Build-Release.ps1`, `Test-ReleaseSignatures.ps1`, `Build-Manual.ps1`, `ManualBuilder`, `dotnet-tools.json` (vpk)
- [x] 4.2 `release.yml` with mandatory assets; `signing-test.yml`; remove `tools/publish.ps1`
- [x] 4.3 Verify: `signing-test.yml` green (#9)
- [ ] 4.4 Prerelease tag (after asking the owner) produces all assets – after `/setup-repository`, not needed to archive

## 5. English only and documentation

- [x] 5.1 Resources English only, `NeutralLanguage` en, no satellite assemblies; German UI names in comments replaced
- [x] 5.2 Manual `docs/manual/` (README, installation, manager, tools, data-and-privacy, troubleshooting)
- [x] 5.3 README from the user's view, `docs/developer.md`, CLAUDE.md, CHANGELOG in English
- [x] 5.4 Decisions 0018–0020; 0001 marked as replaced

## 6. Close

- [x] 6.1 `openspec validate --all --strict`
- [ ] 6.2 After the merge: `openspec archive align-with-mcp-family`
