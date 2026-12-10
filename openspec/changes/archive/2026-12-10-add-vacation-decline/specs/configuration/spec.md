## ADDED Requirements

### Requirement: Vacation helper settings

settings.json SHALL hold a section vacation_decline with mode, rules, look_ahead_days, interval_minutes and template, migrated with the schema version. A missing section SHALL mean mode Off with the default rule and the default template.

#### Scenario: Old settings file
- **WHEN** the manager starts with a settings file without vacation_decline
- **THEN** the helper is Off and the page shows the default rule and template
