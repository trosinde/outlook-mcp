## MODIFIED Requirements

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
