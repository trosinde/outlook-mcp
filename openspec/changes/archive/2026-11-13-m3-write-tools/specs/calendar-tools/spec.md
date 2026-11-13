## ADDED Requirements

### Requirement: Safe delete

outlook_calendar_delete_safe SHALL delete only appointments that have no attendees other than the user. For a meeting with other attendees it MUST NOT delete anything and SHALL fail with INVALID_ARGUMENT, naming outlook_calendar_cancel (organizer) or outlook_calendar_decline (attendee) instead.

#### Scenario: Meeting with attendees
- **WHEN** outlook_calendar_delete_safe is called for a meeting with two attendees
- **THEN** nothing is deleted and the error names outlook_calendar_cancel
