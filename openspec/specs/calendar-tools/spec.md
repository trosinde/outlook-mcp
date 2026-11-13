# calendar-tools Specification

## Purpose

The calendar tools of version 1 (owner spec section 4). The shared rules of mail-tools (dates, Markdown, limits, ids, error codes) apply here too.

## Requirements

### Requirement: Calendar tool names

The server SHALL offer exactly these calendar tools: outlook_calendar_list, outlook_calendar_get, outlook_calendar_check_availability, outlook_calendar_suggest_alternative, outlook_calendar_create, outlook_calendar_create_draft_meeting, outlook_calendar_set_category, outlook_calendar_update, outlook_calendar_create_meeting, outlook_calendar_cancel, outlook_calendar_decline, outlook_calendar_delete, outlook_calendar_delete_safe. Names MUST NOT change.

#### Scenario: Default tool list
- **WHEN** a client lists tools with default settings
- **THEN** all thirteen calendar tools appear under their exact names

### Requirement: Default rights of calendar tools

Reading tools (list, get, check_availability, suggest_alternative), create (own appointment), create_draft_meeting and set_category SHALL default to allowed. create_meeting, cancel, decline, delete and delete_safe SHALL default to ask; update follows the next requirement.

#### Scenario: Cancel asks by default
- **WHEN** outlook_calendar_cancel is called with default settings
- **THEN** an approval is requested before attendees are notified

### Requirement: Update asks when attendees are affected

outlook_calendar_update SHALL run without approval for appointments without attendees and SHALL require approval whenever attendees are affected.

#### Scenario: Meeting with attendees
- **WHEN** update changes the time of a meeting with attendees
- **THEN** an approval is requested before Outlook sends updates

### Requirement: Draft meetings are not sent

outlook_calendar_create_draft_meeting SHALL create a meeting with attendees that is saved but not sent.

#### Scenario: Draft meeting
- **WHEN** a draft meeting with two attendees is created
- **THEN** it exists in the calendar and no invitation was sent

### Requirement: Occurrences of series

outlook_calendar_list SHALL return each occurrence of a recurring series in the requested range as its own item with its own id, and outlook_calendar_get SHALL return that occurrence.

#### Scenario: Weekly meeting
- **WHEN** a weekly series lies in a two-week range
- **THEN** two items with different ids are listed

### Requirement: Free slots

outlook_calendar_suggest_alternative SHALL return up to max_suggestions free slots of the requested duration in which the user and all given attendees are free, inside working hours (default 08:00–18:00 local, Monday to Friday), starting at full quarter hours, earliest first.

#### Scenario: Busy morning
- **WHEN** all attendees are busy until 11:00 and a 30-minute slot is requested from 08:00
- **THEN** the first suggestion starts at 11:00

### Requirement: Safe delete

outlook_calendar_delete_safe SHALL delete only appointments that have no attendees other than the user. For a meeting with other attendees it MUST NOT delete anything and SHALL fail with INVALID_ARGUMENT, naming outlook_calendar_cancel (organizer) or outlook_calendar_decline (attendee) instead.

#### Scenario: Meeting with attendees
- **WHEN** outlook_calendar_delete_safe is called for a meeting with two attendees
- **THEN** nothing is deleted and the error names outlook_calendar_cancel
