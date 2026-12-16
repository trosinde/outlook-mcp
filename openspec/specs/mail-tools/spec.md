# mail-tools Specification

## Purpose

The mail tools of version 1 and the rules all tools share (owner spec section 4). Parameters not fixed here are decided during implementation and documented in docs/tools.md.

## Requirements

### Requirement: Mail tool names

The server SHALL offer exactly these mail tools: outlook_mail_list_accounts, outlook_mail_list, outlook_mail_list_categories, outlook_mail_get, outlook_mail_create_draft, outlook_mail_set_category, outlook_mail_set_followup, outlook_mail_clear_followup, outlook_mail_send, outlook_mail_reply, outlook_mail_delete, outlook_mail_save_attachments. Names MUST NOT change so existing prompts keep working.

#### Scenario: Default tool list
- **WHEN** a client lists tools with default settings
- **THEN** all twelve mail tools appear under their exact names

### Requirement: Default rights of mail tools

Reading tools (list_accounts, list, list_categories, get), create_draft and the marking tools (set_category, set_followup, clear_followup) SHALL default to allowed. send, reply and delete SHALL default to ask.

#### Scenario: Send asks by default
- **WHEN** outlook_mail_send is called with default settings
- **THEN** an approval is requested before anything is sent

### Requirement: Dates with time zone

Date values SHALL be ISO 8601 with time zone. A value without time zone SHALL be read as the computer's local time, and the answer SHALL name that time zone.

#### Scenario: Local time
- **WHEN** a client passes 2026-11-12T09:00 without offset
- **THEN** the local time zone is applied and named in the answer

### Requirement: Markdown in, HTML stored

Text for mails and appointments SHALL be accepted as Markdown and stored as HTML. When reading, HTML SHALL be returned as Markdown.

#### Scenario: Draft body
- **WHEN** a draft is created with a Markdown list
- **THEN** Outlook shows an HTML list and outlook_mail_get returns the list as Markdown

### Requirement: Bounded lists

Lists SHALL be limited to 50 entries by default and 500 at most, and SHALL report whether more results exist.

#### Scenario: More results
- **WHEN** a folder has 120 matching mails and no limit is given
- **THEN** 50 are returned and the answer says more exist

### Requirement: Several accounts, own senders only

Several accounts SHALL be supported. The sender SHALL be selectable when sending, but only from the user's own accounts; sending SHALL be possible only from Exchange accounts, PST files are read-only.

#### Scenario: Foreign sender
- **WHEN** a client asks to send from a shared mailbox of another person
- **THEN** the call fails and nothing is sent

### Requirement: Fixed error codes

Errors SHALL be returned as MCP errors with a fixed code, at least OUTLOOK_NOT_RUNNING, NEW_OUTLOOK_UNSUPPORTED, NOT_FOUND, DENIED_BY_POLICY, DENIED_BY_USER and SECURITY_PROMPT.

#### Scenario: Unknown id
- **WHEN** outlook_mail_get is called with an id that no longer exists
- **THEN** the error code is NOT_FOUND

### Requirement: Category filter on mail list

outlook_mail_list SHALL accept a filter category (exact name, case-insensitive). Filtering SHALL happen in Outlook with Restrict on [Categories], not afterwards in the server. Every hit SHALL include its categories and its id for outlook_mail_get and outlook_mail_create_draft.

#### Scenario: Newest five of a category
- **WHEN** outlook_mail_list is called with category, folder=inbox, limit=5, sorted by received descending
- **THEN** exactly the newest five mails with that category are returned

### Requirement: Reply drafts

outlook_mail_create_draft SHALL be able to create a draft as reply to an existing mail (parameter reply_to_id): recipients, "AW:" subject and history SHALL come from the original mail, and nothing SHALL be sent.

#### Scenario: Reply draft
- **WHEN** create_draft is called with reply_to_id of a received mail
- **THEN** a draft addressed to the sender with the quoted history exists and no mail left the outbox

### Requirement: Set and remove categories

outlook_mail_set_category SHALL set and remove categories on a mail, and Outlook SHALL show the change immediately.

#### Scenario: Remove category
- **WHEN** a category is removed from a mail
- **THEN** Outlook no longer shows it on that mail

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

### Requirement: Markdown without raw HTML

Markdown bodies SHALL be converted to HTML with raw HTML in the input disabled, so text from the model cannot hide content or add scripts.

#### Scenario: HTML in the input
- **WHEN** a draft body contains `<span style="display:none">secret</span>`
- **THEN** the stored HTML shows the text literally instead of hiding it

### Requirement: Follow-up flags

outlook_mail_set_followup SHALL accept today, tomorrow, this_week, next_week, no_date or a due date, and outlook_mail_clear_followup SHALL remove the flag.

#### Scenario: Flag for tomorrow
- **WHEN** set_followup is called with tomorrow
- **THEN** Outlook shows the mail flagged with tomorrow's due date

### Requirement: Conversation and change time on mails

outlook_mail_list and outlook_mail_get SHALL return for every mail its conversation id (`conversation_id`, Outlook's ConversationID, may be null for items without one) and its last modification time (`last_modified`, ISO 8601 with offset in the computer's time zone, like `received`). The fields are additive; existing fields keep their names and meaning.

#### Scenario: Reply in the same thread
- **WHEN** a reply to a listed mail arrives in the inbox
- **THEN** the reply is listed with the same `conversation_id` as the original and its own `last_modified`

#### Scenario: Category change
- **WHEN** a category is added to a mail and the mail is listed again
- **THEN** its `last_modified` is later than before

### Requirement: Save attachments

outlook_mail_save_attachments SHALL save the attachments of one mail (parameter `id`) into an absolute folder (`target_folder`), optionally only those named in `names`, and SHALL return per attachment `name`, `path`, `size`, `text`, `text_truncated` and `skipped_reason`. The tool SHALL NOT change the mail.

#### Scenario: Mail unchanged
- **WHEN** the attachments of a mail are saved
- **THEN** the mail's categories, read flag and `last_modified` are the same as before

### Requirement: Text from attachments

With `extract_text` (default true) the tool SHALL return the text of `.txt`, `.md`, `.csv`, `.docx`, `.xlsx`, `.pptx` and `.pdf` attachments, at most `max_chars` characters each (default 20000). Other types SHALL be saved with `text` null.

#### Scenario: PDF with text
- **WHEN** a mail with one PDF attachment is saved into an allowed folder
- **THEN** the file exists in the folder and the answer contains its text, cut at `max_chars` with `text_truncated` true if longer

#### Scenario: Unsupported type
- **WHEN** a `.zip` attachment is saved
- **THEN** the file is saved and `text` is null

### Requirement: Size limit and safe file names

Attachments larger than 25 MB SHALL be skipped with `skipped_reason` "too_large". File names SHALL be reduced to a plain file name without path parts or reserved device names; an existing file SHALL NOT be overwritten, a counter SHALL be appended instead.

#### Scenario: Name with path parts
- **WHEN** an attachment is named `..\..\evil.txt`
- **THEN** it is saved as `evil.txt` inside the target folder

#### Scenario: Same name twice
- **WHEN** the target folder already contains `offer.pdf` and an attachment `offer.pdf` is saved
- **THEN** the new file is saved as `offer (2).pdf` and the old file is unchanged

### Requirement: Attachments only into allowed folders

outlook_mail_save_attachments SHALL only write below a folder listed in the setting «Allowed attachment folders». The target folder SHALL be resolved to its full path (including `..`, symbolic links and junctions) before the check; UNC paths SHALL be refused. A target outside every allowed folder, or any call while the list is empty, SHALL return the error code TARGET_NOT_ALLOWED and write nothing.

#### Scenario: Empty list
- **WHEN** no folder is allowed and the tool is called
- **THEN** the error code is TARGET_NOT_ALLOWED and no file is written

#### Scenario: Escape with dots
- **WHEN** the allowed folder is `C:\Users\max\tp\daten` and the target is `C:\Users\max\tp\daten\..\other`
- **THEN** the error code is TARGET_NOT_ALLOWED

### Requirement: Default right of saving attachments

outlook_mail_save_attachments SHALL belong to the group «Mail lesen», SHALL be allowed in read-only mode, and SHALL have a per-tool default of ask, because it writes files to disk. The owner MAY override it to allowed.

#### Scenario: First use
- **WHEN** outlook_mail_save_attachments is called with default settings and an allowed target
- **THEN** an approval is requested before any file is written
