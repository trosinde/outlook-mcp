## ADDED Requirements

### Requirement: View in window shows the whole text

The approval dialog SHALL show the beginning of the text and SHALL offer View in window, which widens the dialog, makes it resizable and shows the whole text. The whole text SHALL only be shown on screen and MUST NOT be written to the audit log or the technical log.

#### Scenario: Long mail
- **WHEN** a mail of several pages waits for approval and the user clicks View in window
- **THEN** the dialog shows the whole text and Approve and Deny still answer the same request
