## ADDED Requirements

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
