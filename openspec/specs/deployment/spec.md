# deployment Specification

## Purpose

Build, installer, ZIP variant and CI (owner spec section 8).

## Requirements

### Requirement: Self-contained build

The product SHALL be published self-contained for win-x64 in Release, so no .NET runtime needs to be installed on the target computer.

#### Scenario: Clean computer
- **WHEN** the published files are started on a computer without .NET
- **THEN** manager and bridge run

### Requirement: Per-user installer

A Velopack installer `OutlookMcp-win-Setup.exe` SHALL install per user into %LOCALAPPDATA%\OutlookMcp without administrator rights, SHALL update from a folder or feed and SHALL uninstall from Windows "Apps" (no MSI, no MSIX, no script for the user). Uninstall SHALL remove the program and the autostart entry of the installed copy and leave no running process; settings, audit log and the autostart entry of a portable copy SHALL stay.

#### Scenario: Uninstall
- **WHEN** the user uninstalls from Windows Apps
- **THEN** no autostart entry for the installed copy and no running manager or bridge remain
- **AND** %APPDATA%\OutlookMcp\settings.json and %LOCALAPPDATA%\OutlookMcpData\audit.db still exist

#### Scenario: Portable autostart survives
- **WHEN** autostart points to a portable copy in C:\Tools\OutlookMcp and the setup is uninstalled
- **THEN** the autostart entry is unchanged

### Requirement: ZIP variant

A ZIP SHALL be provided that can be extracted to any folder and started with OutlookMcpManager.exe without installation. Settings and audit log SHALL still live in the user profile. Client registration and autostart SHALL use the actual folder of the executable. Updates SHALL be manual; removal SHALL be: autostart off, delete the folder.

#### Scenario: Any folder
- **WHEN** the ZIP is extracted to an arbitrary folder and Claude Code is registered from there
- **THEN** Claude Code finds and calls the tools

### Requirement: First start

On first start the manager SHALL detect Outlook, create the settings and offer on the MCP-Clients page to register Claude Code.

#### Scenario: First start
- **WHEN** the manager starts without settings file
- **THEN** settings are created and the MCP-Clients page offers to register Claude Code

### Requirement: CI pipeline

`.github/workflows/ci.yml` SHALL run on every pull request, on push to main and manually, with the token permission `contents: read`, and SHALL contain the jobs `Build and test (Windows)` (build with warnings as errors, tests without the category Outlook, coverage gate, manual HTML), `OpenSpec validate` and `Core tests (Linux) and licences`. `.github/workflows/release.yml` SHALL publish a release from a tag without manual steps.

#### Scenario: Pull request
- **WHEN** a pull request is opened
- **THEN** the checks `Build and test (Windows)`, `OpenSpec validate` and `Core tests (Linux) and licences` run

#### Scenario: Failing test
- **WHEN** a pull request makes a test in tests/OutlookMcp.Tests fail
- **THEN** the check `Build and test (Windows)` fails and the pull request cannot be merged

### Requirement: Versioning

Versions SHALL follow SemVer and SHALL come from the Git tag. CHANGELOG.md SHALL be maintained.

#### Scenario: Tag
- **WHEN** the tag v2.0.0 is pushed
- **THEN** the artifacts carry version 2.0.0

### Requirement: Central build settings

The SDK version SHALL be pinned in global.json; language version, nullable, warnings as errors and analyzers SHALL be set once in Directory.Build.props, and package versions once in Directory.Packages.props.

#### Scenario: Package version
- **WHEN** a project references a package
- **THEN** its version comes from Directory.Packages.props only

### Requirement: Specs checked in CI

The pipeline SHALL run openspec validate in strict mode and SHALL fail if a spec or change is invalid.

#### Scenario: Invalid change
- **WHEN** a pull request contains a requirement without scenario
- **THEN** the pipeline fails before building

### Requirement: Coverage gate for Core

The pipeline SHALL fail when the line coverage of OutlookMcp.Core is below 80 %.

#### Scenario: Untested code
- **WHEN** Core code is added without tests and coverage drops to 75 %
- **THEN** the pipeline fails

### Requirement: Signed releases

Regular releases SHALL be signed with the own code signing certificate `CN=Outlook MCP Manager` from the repository secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`: the setup and the own binaries `OutlookMcpManager.exe`, `OutlookMcp.exe` and `OutlookMcp.Outlook.dll`, each with an RFC 3161 timestamp. Prereleases (tag with `-`) MAY be unsigned; a regular release without the certificate SHALL fail. The PFX password SHALL never appear on a command line or in a log.

#### Scenario: Regular release without certificate
- **WHEN** the tag v2.0.0 is pushed and SIGNING_PFX_BASE64 is not set
- **THEN** the release workflow fails before building

### Requirement: Signature verification

After packaging, `build/Test-ReleaseSignatures.ps1` SHALL verify the setup, every executable and the own DLL in the Velopack package and in the portable zip, and SHALL fail the release, naming the file, if a signature is missing, invalid or from another certificate.

#### Scenario: Tampered binary
- **WHEN** OutlookMcp.Outlook.dll in the portable zip is changed after signing
- **THEN** the signature check fails and names OutlookMcp.Outlook.dll

### Requirement: Release assets

A release SHALL publish `OutlookMcp-win-Setup.exe`, `OutlookMcp-<version>-portable.zip` (without Update.exe), `OutlookMcp-Manual-<version>.pdf`, the Velopack update files (`*-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json`) and `SHA256SUMS.txt` with the SHA-256 of every other asset. The workflow SHALL fail if one of them is missing. The fake adapter SHALL never be shipped.

#### Scenario: Complete release
- **WHEN** the tag v2.0.0 is released
- **THEN** the GitHub release has all listed assets and SHA256SUMS.txt matches each of them

### Requirement: User manual shipped

The user manual SHALL be written in English in docs/manual/ (README.md with the chapter table plus one file per chapter) and SHALL be built into one PDF by build/Build-Manual.ps1. The PDF SHALL be part of the setup, of the portable zip and a separate release asset.

#### Scenario: Broken chapter link
- **WHEN** docs/manual/README.md links a chapter file that does not exist
- **THEN** the check `Build and test (Windows)` fails

### Requirement: No GPL or AGPL dependencies

The CI SHALL fail when a direct or transitive NuGet dependency is licensed under GPL or AGPL.

#### Scenario: GPL package
- **WHEN** a pull request adds a package licensed under GPL-3.0
- **THEN** the job `Core tests (Linux) and licences` fails and names the package

### Requirement: Data folder survives updates and uninstall

Audit database and technical log SHALL live in %LOCALAPPDATA%\OutlookMcpData, never in the install folder %LOCALAPPDATA%\OutlookMcp. On start the manager SHALL move audit.db (with -wal and -shm) and logs\ once from %LOCALAPPDATA%\OutlookMcp when the new folder has none of them; existing data SHALL never be overwritten.

#### Scenario: Upgrade from 0.2.0-rc.1
- **WHEN** %LOCALAPPDATA%\OutlookMcp\audit.db exists and %LOCALAPPDATA%\OutlookMcpData does not
- **THEN** after the start audit.db and logs\ are in %LOCALAPPDATA%\OutlookMcpData and no longer in the old folder

### Requirement: Update from the window

The installed Manager SHALL check the GitHub releases for a newer version at start and every 6 hours, SHALL show the result in the footer and on Settings, and SHALL install it on request and restart in the tray. Before installing it SHALL ask with a yes/no question that names the new and the installed version; on No nothing SHALL be downloaded. A prerelease installation (version with `-`) SHALL also consider prereleases; a regular installation SHALL NOT. The portable version SHALL only link to the release page.

#### Scenario: New version
- **WHEN** a newer release exists and the user clicks Install update and confirms
- **THEN** the Manager downloads it, applies it and starts again with settings and audit log kept

#### Scenario: User declines
- **WHEN** the user clicks Install update and answers No
- **THEN** nothing is downloaded and the footer still shows the update

#### Scenario: Release candidate follows release candidates
- **WHEN** 2.1.0-rc.1 is installed and 2.1.0-rc.2 is released
- **THEN** 2.1.0-rc.2 is offered; with 2.0.0 installed it is not
