## RENAMED Requirements

- FROM: `### Requirement: Page Einstellungen`
- TO: `### Requirement: Page Settings`

## MODIFIED Requirements

### Requirement: Page Settings

The page Settings SHALL offer start with Windows, audit retention (default 30 days), log level, and version and update. There SHALL be no language setting.

#### Scenario: Language
- **WHEN** the user opens the page Settings
- **THEN** there is no language choice and all texts are English

#### Scenario: Retention
- **WHEN** the user sets the audit retention to 60 days
- **THEN** settings.json contains audit_retention_days 60 and entries younger than 60 days are kept

### Requirement: Technology of the UI

The UI SHALL use MVVM with CommunityToolkit.Mvvm and the built-in Fluent theme, SHALL follow the Windows light/dark setting, SHALL take all texts from English resources (decision 0018), SHALL be fully usable by keyboard and SHALL keep logic out of code-behind.

#### Scenario: Dark mode
- **WHEN** Windows is set to dark mode
- **THEN** the window and dialogs are dark

#### Scenario: German Windows
- **WHEN** the manager runs on a Windows with German display language
- **THEN** all texts of tray, dialogs and toasts are English
