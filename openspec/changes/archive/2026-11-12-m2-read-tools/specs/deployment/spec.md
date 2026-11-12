## ADDED Requirements

### Requirement: Coverage gate for Core

The pipeline SHALL fail when the line coverage of OutlookMcp.Core is below 80 %.

#### Scenario: Untested code
- **WHEN** Core code is added without tests and coverage drops to 75 %
- **THEN** the pipeline fails
