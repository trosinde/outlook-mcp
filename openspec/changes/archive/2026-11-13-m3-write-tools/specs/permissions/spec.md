## ADDED Requirements

### Requirement: Rights per group with per-tool overrides

Rights SHALL be stored per tool group as on the UI template (Mail lesen, Mail ändern, Mail senden, Mail löschen, Kalender lesen, Kalender ändern, Kalender senden, Kalender löschen) and MAY be overridden per tool. The effective level of a tool SHALL be its override if set, otherwise its group's level.

#### Scenario: Override inside a group
- **WHEN** «Mail senden» is ask and outlook_mail_reply is overridden to blocked
- **THEN** outlook_mail_send asks and outlook_mail_reply is not offered

### Requirement: One gate for every call

Every tool call SHALL pass one gate in this order: policy, approval if needed, execution, audit. No tool SHALL reach a store any other way. A call whose approval is denied or times out MUST NOT reach the store.

#### Scenario: Denied send
- **WHEN** the user rejects an approval for outlook_mail_send
- **THEN** the store's send operation is never called and the audit entry says denied by user

### Requirement: Toast and dialog answer the same request

An approval SHALL show the dialog and a Windows toast with Freigeben and Ablehnen. Both SHALL answer the same request; the first answer wins and closes the other. The dialog SHALL name the client as it introduced itself in initialize.

#### Scenario: Answer in the toast
- **WHEN** the user clicks Freigeben in the toast
- **THEN** the dialog closes and the call runs
