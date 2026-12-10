## ADDED Requirements

### Requirement: Helper actions are audited

Every action of the vacation helper SHALL be stored in the audit log with client "Vacation decline", tool outlook_calendar_decline, subject, organizer, start, mode (automatic or approved), whether the text was edited, whether the default or a custom template was used, the result and the approver. Report-only findings SHALL be logged with result reported. The decline text SHALL not be stored.

#### Scenario: Automatic decline
- **WHEN** the helper declines an invitation in mode Automatic
- **THEN** the log shows client Vacation decline, the subject, mode automatic and result OK, but no decline text
