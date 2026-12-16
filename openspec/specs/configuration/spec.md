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

### Requirement: Registry is the truth for autostart

Whether autostart is on SHALL be read from the HKCU Run entry itself and SHALL NOT be stored anywhere else. Autostart SHALL count as on only if the entry starts this very OutlookMcpManager.exe; an entry for another folder SHALL be replaced when the user switches autostart on.

#### Scenario: Folder moved
- **WHEN** the Run entry points to OutlookMcpManager.exe in a folder that is no longer used
- **THEN** autostart shows as off, and switching it on rewrites the entry to the current folder

### Requirement: Autostart starts into the tray

The autostart entry SHALL start the manager with the switch --autostart; the manager SHALL then run in the tray without opening a window.

#### Scenario: Windows sign-in
- **WHEN** the user signs in to Windows with autostart on
- **THEN** the manager runs in the tray and no window opens

### Requirement: Unknown settings are kept

Settings written by a newer version or by hand SHALL be read without loss: unknown keys SHALL be kept when the file is saved again, and an unreadable file SHALL be kept as a backup and replaced by defaults.

#### Scenario: Broken file
- **WHEN** settings.json contains invalid JSON at start-up
- **THEN** it is renamed to settings.json.broken-<time>, defaults are used and the tray shows a hint

### Requirement: Vacation helper settings

settings.json SHALL hold a section vacation_decline with mode, rules, look_ahead_days, interval_minutes and template, migrated with the schema version. A missing section SHALL mean mode Off with the default rule and the default template.

#### Scenario: Old settings file
- **WHEN** the manager starts with a settings file without vacation_decline
- **THEN** the helper is Off and the page shows the default rule and template

### Requirement: Default sender

settings.json SHALL have default_account, set on the Accounts page. A tool called without account SHALL use this account when it is visible, otherwise the Outlook default account.

#### Scenario: Own default
- **WHEN** default_account names a visible Exchange account and outlook_mail_send is called without account
- **THEN** the mail is sent from that account

### Requirement: Allowed attachment folders

The settings SHALL hold a list «Allowed attachment folders» of absolute local folders, empty by default, editable on the settings page (add with a folder picker, remove). Only these folders and their subfolders MAY be targets of outlook_mail_save_attachments. Changes SHALL take effect without restarting the manager.

#### Scenario: Add a folder
- **WHEN** the owner adds `C:\Users\max\tagesplanung\daten` on the settings page
- **THEN** the folder is saved in settings.json and the next call with a target below it is accepted

#### Scenario: Default
- **WHEN** the manager starts with a new settings file
- **THEN** the list is empty
