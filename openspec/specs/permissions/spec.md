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
