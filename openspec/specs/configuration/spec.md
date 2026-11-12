# configuration Specification

## Purpose

Where settings and data live and how secrets are handled (owner spec section 7). Everything is in the user profile.

## Requirements

### Requirement: Settings file

Settings and rights SHALL be stored in %APPDATA%\OutlookMcp\settings.json with a versioned schema, migrated at start-up and written atomically. Editing a configuration file by hand SHALL never be necessary.

#### Scenario: Interrupted write
- **WHEN** the manager is killed while saving settings
- **THEN** the previous or the new settings file is complete, never a partial one

#### Scenario: Old schema
- **WHEN** the manager starts with a settings file of an older schema version
- **THEN** the file is migrated and saved in the current version

### Requirement: Autostart only when chosen

Autostart SHALL use HKCU\Software\Microsoft\Windows\CurrentVersion\Run only, and only when the user chose it. The entry SHALL point to the actual folder of OutlookMcpManager.exe.

#### Scenario: Default
- **WHEN** the manager is started for the first time
- **THEN** no autostart entry exists

### Requirement: No secrets in files

Outlook SHALL use the signed-in Windows profile; the server needs no secret for it. Should a secret ever be needed, it SHALL be stored encrypted with DPAPI (CurrentUser), never in plain text and never in .env.

#### Scenario: Repository content
- **WHEN** the repository is searched for passwords or tokens
- **THEN** none are found

### Requirement: No administrator rights

Installation and operation MUST NOT need administrator rights: no service, no HKLM, no Program Files, no EventLog.

#### Scenario: Locked-down machine
- **WHEN** a standard user without admin rights and with blocked PowerShell execution installs and starts the product
- **THEN** it works without elevation prompt
