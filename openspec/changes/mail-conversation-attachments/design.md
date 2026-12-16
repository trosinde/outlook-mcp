# Design

## Context

See proposal.md – Why. Today `MailSummary` carries id, subject, sender, received, read flag, categories and a has-attachments
flag; `MailMessage` adds recipients, body, attachment names/sizes and the conversation topic. `IMailStore` only reads.
Rights are stored per group with optional per-tool overrides; `ToolCatalogInfo.DefaultLevel` decides a group's default.
The COM adapter runs on one STA thread with a watchdog. Core must build under Linux (no Windows or COM types).

## Goals / Non-Goals

**Goals:**
- Additive fields only; existing clients see no change except two new properties.
- Attachment files never land outside an allowed folder, whatever the client passes.
- Text extraction runs outside the STA thread so a large PDF cannot block Outlook calls.

**Non-Goals:**
- OCR, old binary Office formats, archives, `.msg` contents.
- A new permission group (decision 0024: per-tool override is enough for `outlook_calendar_delete_safe`).

## Decisions

### D1 – Fields on the summary, not a new tool
`ConversationId` and `LastModified` are added to `MailSummary` (and so to `MailMessage.Summary`) and to the output
records. Both are cheap COM properties already on the item.
Alternatives: a separate `outlook_mail_get_thread` tool (more calls, more tokens for the daily job); only on `get`
(the job would have to read every mail to see changes – the opposite of the goal).

### D2 – Saving in the adapter, extracting in Core
New store method `IMailStore.SaveAttachmentsAsync(id, folder, names, ct)` returns per attachment the saved path and size
(or a skip reason). The COM adapter calls `Attachment.SaveAsFile` on the STA thread; the fake adapter writes the bytes it
holds. Text extraction (`IAttachmentTextExtractor` in Core) runs afterwards on a worker thread on the saved files.
Alternatives: extracting in the adapter (keeps the STA thread busy, COM-specific); returning bytes over MCP (large
answers, base64 in client context).

### D3 – Path check in Core before the adapter is called
`AttachmentTargetPolicy` resolves `target_folder` with `Path.GetFullPath`, then resolves symbolic links/junctions of
every existing segment (`FileSystemInfo.ResolveLinkTarget(returnFinalTarget: true)`), refuses UNC and device paths, and
checks it is equal to or below an allowed folder (case-insensitive, with trailing separator). File names are reduced
with `Path.GetFileName`, invalid characters replaced, reserved names (CON, NUL, COM1 …) prefixed with `_`. The check runs
before the adapter, and the adapter writes only to the paths Core computed.
Alternatives: a fixed folder under `%LOCALAPPDATA%\OutlookMcpData\attachments` (simpler, but the daily job wants the files
next to its task folder); trusting the client path (rejected).

### D4 – Rights: group «Mail lesen», per-tool default ask
The tool changes nothing in Outlook, so it stays usable in read-only mode and belongs to «Mail lesen». Writing to disk
justifies a per-tool default of ask (new `ToolCatalogInfo` entry with a default override). The owner sets it to allow for
the daily job.
Alternatives: «Mail ändern» (blocked by read-only, wrong meaning); a new group (UI template has eight groups; adding one
needs an owner decision).

### D5 – Libraries
`UglyToad.PdfPig` (Apache-2.0) for PDF text, `DocumentFormat.OpenXml` (MIT) for docx/xlsx/pptx; plain text with BOM
detection. Both are pure .NET, run on Linux for Core tests, start no Office process and execute no macros. Versions
pinned in `Directory.Packages.props`, reason in the PR, licence check passes.
Alternatives: Windows IFilter (Windows-only, not in Core); Office COM (needs Office, slow, macro risk).

### D6 – delete_safe for the daily job (decision 0024)
No code change. The owner sets a per-tool override «allow» for `outlook_calendar_delete_safe`; «Kalender löschen» and
`outlook_calendar_delete` stay ask. Recorded in `docs/decisions/0024-loeschen-eigener-termine.md` (German) with the
alternatives (allow the whole group – rejected by the owner; a new group – not needed).

## Risks / Trade-offs

- [Malformed or huge PDF/Office file slows or crashes extraction] → 25 MB limit, extraction per file with timeout
  (10 s) and try/catch; on failure the file is saved, `text` null, `skipped_reason` "text_failed".
- [Symlink created between check and write] → write with `FileMode.CreateNew` into the checked folder only; the
  adapter receives full file paths, never folder plus client name.
- [Outlook security prompt on SaveAsFile] → mapped to the existing SECURITY_PROMPT error.
- [Two new packages widen the supply chain] → pinned versions, licence check, Dependency-Track as for the family.
- [`last_modified` changes when the mail is only read] → documented in tools.md: it reflects any change, including the
  read flag; clients compare it as "something changed", not as "new content".

## Migration Plan

Settings schema +1: new empty list `allowedAttachmentFolders`; migration adds it. No other migration. Rollback: older
version ignores the unknown setting (requirement "Unknown settings are kept").
