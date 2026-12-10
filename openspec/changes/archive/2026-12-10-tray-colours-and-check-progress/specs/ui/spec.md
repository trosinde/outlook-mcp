## ADDED Requirements

### Requirement: Tray menu shows states in colour

The tray menu SHALL open with a left or right click and SHALL show the state in colour like the other MCP servers: a dot in the colour of the tray icon next to the status line, and the rows Classic Outlook and Vacation decline with a coloured state label (green OK or Automatic, yellow attention or Ask, red unusable, grey off). Every colour SHALL come with a word.

#### Scenario: Outlook closed
- **WHEN** Outlook is not running and the user opens the tray menu
- **THEN** the dot under the title is red and the row Classic Outlook shows a red label “Not running”

#### Scenario: Vacation helper running
- **WHEN** the vacation helper is checking the calendar
- **THEN** the row Vacation decline shows the progress below its mode label

### Requirement: Tray menu switches show their state

Every switch that is on (Read only, Vacation decline on, Start with Windows) SHALL show a check mark, pending approvals SHALL show their number as a yellow label, and the menu SHALL close on Escape, when it loses focus and after every choice.

#### Scenario: Switch on
- **WHEN** Read only is on
- **THEN** the entry Read only shows a check mark
