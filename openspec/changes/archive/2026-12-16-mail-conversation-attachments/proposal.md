# Proposal

## Why

The owner's daily planning job (a local PowerShell script that talks to `OutlookMcp.exe` over stdio every morning at
6:00, unattended) files each mail with category A or B as a task, plans focus blocks in the calendar and wants a
task folder with the mail and its attachments. Two things are missing in the server today: a reliable way to see
that a known mail thread got a new reply or that a mail changed, and a way to get attachments out of Outlook as
files and as text. Without them the job either re-reads every mail every day or misses replies, and it cannot use
attachments at all.

## What Changes

- `outlook_mail_list` and `outlook_mail_get` return two more fields per mail: `conversation_id` (Outlook's
  ConversationID) and `last_modified` (LastModificationTime, local time with offset like `received`). Additive,
  existing fields unchanged.
- New tool **`outlook_mail_save_attachments`**: saves the attachments of one mail into a target folder and returns,
  per attachment, name, path, size and – for `.txt .md .csv .docx .xlsx .pptx .pdf` – the extracted text (bounded by
  `max_chars`). Embedded items and other types are saved without text.
- **Allowed attachment folders**: new setting (list of absolute folders, default empty). The tool only writes below
  one of them; an empty list means the tool refuses every call. Editable on the settings page.
- Rights: the new tool belongs to the group «Mail lesen» (it changes nothing in Outlook and works in read-only mode)
  but has a **per-tool default of ask**, because it writes files to disk.
- Audit: each saved attachment is logged with name, size and target path, never its content.
- Documentation: `docs/manual/tools.md`, README tool list.

Not changed in code, but recorded (decision 0024): the owner allows `outlook_calendar_delete_safe` for the
unattended job with the **existing per-tool override** (allow), so only own appointments without attendees can be
deleted without asking; the group «Kalender löschen» and `outlook_calendar_delete` stay on ask.

### Out of scope

- OCR of scanned PDFs or images; text from `.msg`, `.zip`, `.doc`, `.xls`, `.ppt` (old binary formats).
- Saving attachments of calendar items.
- A new permission group for `outlook_calendar_delete_safe` (the per-tool override already covers decision B).
- Any change to the daily planning job itself (separate repository).
- Changing categories or any other write on the mail when saving attachments.

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `mail-tools`: twelve tools instead of eleven; mails carry `conversation_id` and `last_modified`; new requirement
  for saving attachments with text extraction, size limit, safe file names and the default right.
- `configuration`: new setting «Allowed attachment folders».
- `audit-logging`: saved attachments are audited without content.

## Impact

- Core: mail summary/detail models and output shapes, tool catalog (new tool, group «Mail lesen», default ask),
  new tool class, path check, text extraction behind an interface.
- Outlook adapter: read ConversationID and LastModificationTime; save attachments via `Attachment.SaveAsFile`.
- Fake adapter and contract tests: new fields and attachments with content.
- Manager: settings page field for allowed folders.
- New packages (reason in the PR, versions in `Directory.Packages.props`, licence check): `UglyToad.PdfPig`
  (Apache-2.0) for PDF text, `DocumentFormat.OpenXml` (MIT) for docx/xlsx/pptx.

## Acceptance criteria (spec section 9)

Contributes to "All tools of version 1 work" (tool list and default rights) and "No mail content in logs" (audit of
saved attachments). New criteria in the `mail-tools` delta.
