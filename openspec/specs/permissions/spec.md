# permissions Specification

## Purpose

What the AI may do. Reading, drafting and marking run without asking; anything that sends mail, notifies other people or deletes needs the user's approval by default (owner spec section 5).

## Requirements

### Requirement: Three levels per tool

Every tool SHALL have one of three levels: allowed, ask, blocked. Defaults SHALL be those of the tool tables in mail-tools and calendar-tools, and the user SHALL be able to change them in the window.

#### Scenario: Change a level
- **WHEN** the user sets outlook_mail_delete to blocked
- **THEN** the setting is saved and applies to all clients

### Requirement: Blocked tools are not offered

Blocked tools SHALL NOT appear in tools/list. Every change to the rights SHALL be announced to connected clients with notifications/tools/list_changed.

#### Scenario: Block while connected
- **WHEN** a tool is blocked while a client is connected
- **THEN** the client receives tools/list_changed and the tool is gone from its next list

### Requirement: Read-only switch

A switch "Nur lesen" SHALL block all changing tools with one click, in the window and in the tray menu.

#### Scenario: Read-only on
- **WHEN** read-only is switched on
- **THEN** clients only see reading tools

### Requirement: Approval by toast and dialog

A call with level ask SHALL show a Windows toast and a dialog with tool, client, account, recipients, subject and the beginning of the text, offering Freigeben, Ablehnen and Im Fenster ansehen. Without an answer within 120 seconds (configurable) the request SHALL be denied with DENIED_BY_USER. A denied or expired request MUST NOT send anything.

#### Scenario: Timeout
- **WHEN** outlook_mail_send waits for approval and nobody answers for 120 seconds
- **THEN** the call fails with DENIED_BY_USER and no mail is sent

#### Scenario: Rejected
- **WHEN** the user clicks Ablehnen
- **THEN** the call fails with DENIED_BY_USER and no mail is sent

### Requirement: Allow for this session

For each tool the user SHALL be able to choose "Für diese Sitzung immer erlauben". It SHALL last until the manager restarts and MUST never be stored permanently.

#### Scenario: Restart
- **WHEN** the manager restarts after a session exception was granted
- **THEN** the tool asks again

### Requirement: Account filter

The user SHALL decide which mailboxes and calendars the AI can see at all. Shared mailboxes of other people SHALL be hidden by default.

#### Scenario: Hidden shared mailbox
- **WHEN** a shared mailbox was not switched visible
- **THEN** it is absent from list_accounts and its items are not returned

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

### Requirement: View in window shows the whole text

The approval dialog SHALL show the beginning of the text and SHALL offer View in window, which widens the dialog, makes it resizable and shows the whole text. The whole text SHALL only be shown on screen and MUST NOT be written to the audit log or the technical log.

#### Scenario: Long mail
- **WHEN** a mail of several pages waits for approval and the user clicks View in window
- **THEN** the dialog shows the whole text and Approve and Deny still answer the same request
