# Spec Delta

## MODIFIED Requirements

### Requirement: Mail tool names

The server SHALL offer exactly these mail tools: outlook_mail_list_accounts, outlook_mail_list, outlook_mail_list_categories, outlook_mail_get, outlook_mail_create_draft, outlook_mail_set_category, outlook_mail_set_followup, outlook_mail_clear_followup, outlook_mail_send, outlook_mail_reply, outlook_mail_delete, outlook_mail_save_attachments. Names MUST NOT change so existing prompts keep working.

#### Scenario: Default tool list
- **WHEN** a client lists tools with default settings
- **THEN** all twelve mail tools appear under their exact names

## ADDED Requirements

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
