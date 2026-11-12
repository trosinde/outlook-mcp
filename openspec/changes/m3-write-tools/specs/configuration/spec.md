## ADDED Requirements

### Requirement: Unknown settings are kept

Settings written by a newer version or by hand SHALL be read without loss: unknown keys SHALL be kept when the file is saved again, and an unreadable file SHALL be kept as a backup and replaced by defaults.

#### Scenario: Broken file
- **WHEN** settings.json contains invalid JSON at start-up
- **THEN** it is renamed to settings.json.broken-<time>, defaults are used and the tray shows a hint
