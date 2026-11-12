## ADDED Requirements

### Requirement: Errors as tool results

A tool that fails SHALL return a tool result marked as error whose content is a JSON object {"error": {"code", "message"}} with one of the fixed codes. Invalid parameters SHALL use INVALID_ARGUMENT.

#### Scenario: Bad date
- **WHEN** outlook_mail_list gets since="yesterday-ish"
- **THEN** the result is an error with code INVALID_ARGUMENT

### Requirement: Folder selection

outlook_mail_list SHALL accept folder as a well-known name (inbox, sent, drafts, deleted, junk, outbox) or as a path of folder names below the account's top folder, separated by "/".

#### Scenario: Subfolder
- **WHEN** folder is "Inbox/Projekte"
- **THEN** mails of that subfolder are listed

### Requirement: Body length limit

outlook_mail_get SHALL return the body as Markdown limited to max_body_chars (default 20,000) and SHALL say when it was cut.

#### Scenario: Long mail
- **WHEN** a mail body has 50,000 characters
- **THEN** 20,000 are returned and body_truncated is true
