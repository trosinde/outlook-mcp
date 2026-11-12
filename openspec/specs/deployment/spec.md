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

A Velopack installer SHALL install per user into %LOCALAPPDATA% without administrator rights, SHALL update from a folder or feed and SHALL uninstall cleanly from Windows "Apps". No MSI, no MSIX and no PowerShell script the user has to run. Uninstall SHALL remove the program and the autostart entry and leave no running process; settings and audit log SHALL stay unless the user chooses "alles entfernen".

#### Scenario: Uninstall
- **WHEN** the user uninstalls from Windows Apps
- **THEN** no autostart entry and no running manager or bridge remain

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

### Requirement: Signing prepared, not required

Version 1 SHALL be unsigned; the build SHALL allow signing later by a switch. The SmartScreen warning is accepted; if the installer is blocked, the ZIP variant is the fallback.

#### Scenario: Unsigned build
- **WHEN** the pipeline runs without a certificate
- **THEN** it produces unsigned artifacts without failing

### Requirement: CI pipeline

GitHub Actions (.github/workflows/build.yml) SHALL build, test and publish on a Windows runner without manual steps. Every run SHALL produce the Velopack installer (OutlookMcp-Setup.exe) and the ZIP; on a Git tag both SHALL also be published as a GitHub release.

#### Scenario: Pull request
- **WHEN** a pull request is opened
- **THEN** the pipeline builds, tests and uploads the artifacts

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
