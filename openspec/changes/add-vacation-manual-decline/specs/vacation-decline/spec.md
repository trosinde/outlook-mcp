## ADDED Requirements

### Requirement: Check now uses the page

Check now SHALL save the page first and SHALL run with the mode, rules and template shown on the page.

#### Scenario: Mode changed, not saved
- **WHEN** the user selects Automatic on the page and clicks Check now without Save
- **THEN** the settings are saved and the check declines the invitations it finds

### Requirement: Manual decline from the page

Every listed invitation SHALL show the decline text it would get, editable per invitation, and a Decline button; Decline all SHALL decline every listed invitation with its text. Manual declines SHALL work in every mode, SHALL count as approved by the user, SHALL write an audit entry with mode manual and without the text, and SHALL be refused while Read only is on. A declined invitation SHALL leave the list and SHALL not be listed again.

#### Scenario: Confirm one by one
- **WHEN** the mode is Off, Check now lists three invitations and the user clicks Decline on the first
- **THEN** that invitation is declined with the text shown, leaves the list, and the other two stay

#### Scenario: Read only
- **WHEN** Read only is on
- **THEN** Decline and Decline all are disabled and nothing is sent
