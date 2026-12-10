## ADDED Requirements

### Requirement: Update from the window

The installed Manager SHALL check the GitHub releases for a newer version at start and every 6 hours, SHALL show the result in the footer and on Settings, and SHALL install it on request and restart. The portable version SHALL only link to the release page.

#### Scenario: New version
- **WHEN** a newer release exists and the user clicks Install update
- **THEN** the Manager downloads it, applies it and starts again with settings and audit log kept
