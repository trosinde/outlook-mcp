## ADDED Requirements

### Requirement: Tray shows Outlook health

The tray icon SHALL be red for every health state except Ready, yellow when Ready and an approval is open, green otherwise. The first line of the tray menu and the tooltip SHALL name the state in plain words (for example "Outlook is not running", "Only the new Outlook is running", "Outlook asks for access – answer the prompt in Outlook").

#### Scenario: Outlook closed
- **WHEN** the user closes Outlook
- **THEN** within 30 seconds the icon is red and the status line says that Outlook is not running

### Requirement: Tray shows the vacation helper

The tray menu SHALL show the helper's mode, the time of the last scan and the number of declines today, a switch to turn the helper on (last mode) or off, and an entry "Recent declines" that opens the log filtered on the helper.

#### Scenario: Switch off
- **WHEN** the user switches the helper off in the tray
- **THEN** no further scan runs and the page shows mode Off

### Requirement: Page Vacation decline

The window SHALL have a page Vacation decline between Log and Settings with: mode, rules, look-ahead and interval, template with placeholder list, preview with a real candidate, found vacation periods and candidates, and the last declines. The layout SHALL follow artboard 11 of the UI proposal; the approval pop-up SHALL follow artboard 12.

#### Scenario: Try rules first
- **WHEN** the user sets mode Report only and saves
- **THEN** the page lists the found periods and candidates and nothing is declined
