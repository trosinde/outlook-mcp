# Spec Delta

## ADDED Requirements

### Requirement: Allowed attachment folders

The settings SHALL hold a list «Allowed attachment folders» of absolute local folders, empty by default, editable on the settings page (add with a folder picker, remove). Only these folders and their subfolders MAY be targets of outlook_mail_save_attachments. Changes SHALL take effect without restarting the manager.

#### Scenario: Add a folder
- **WHEN** the owner adds `C:\Users\max\tagesplanung\daten` on the settings page
- **THEN** the folder is saved in settings.json and the next call with a target below it is accepted

#### Scenario: Default
- **WHEN** the manager starts with a new settings file
- **THEN** the list is empty
