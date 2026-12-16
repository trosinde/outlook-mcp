# Tasks

## 1. Conversation id and change time

- [ ] 1.1 Tests first (Core, contract tests): list and get return `conversation_id` and `last_modified`; reply in the same thread has the same conversation id; category change raises `last_modified` – `dotnet test --project tests/OutlookMcp.Tests` red, then green
- [ ] 1.2 Add `ConversationId` and `LastModified` to `MailSummary` and the output records; map in the fake adapter – tests from 1.1 green
- [ ] 1.3 COM adapter: read `ConversationID` and `LastModificationTime` (local time with offset) – Outlook test with the temporary PST (`--filter-trait "Category=Outlook"`) green

## 2. Allowed attachment folders

- [ ] 2.1 Tests first: setting defaults to empty, migration adds it, unknown settings kept – settings tests green
- [ ] 2.2 Settings schema +1 with `allowedAttachmentFolders`; migration – tests from 2.1 green
- [ ] 2.3 `AttachmentTargetPolicy` tests first: empty list, outside folder, `..`, junction/symlink, UNC, reserved names, duplicate names → `offer (2).pdf` – all cases green
- [ ] 2.4 Implement `AttachmentTargetPolicy` – tests from 2.3 green
- [ ] 2.5 Settings page: list with add (folder picker) and remove, takes effect without restart – UI check against the template and a screenshot in the PR

## 3. Save attachments tool

- [ ] 3.1 Tests first: tool listed under its exact name; group «Mail lesen», per-tool default ask, allowed in read-only mode; TARGET_NOT_ALLOWED writes nothing; 25 MB skip; mail unchanged after the call – red, then green
- [ ] 3.2 `IMailStore.SaveAttachmentsAsync` in Core, fake adapter writes held bytes – contract tests green for fake
- [ ] 3.3 `IAttachmentTextExtractor` with txt/md/csv (BOM detection), docx/xlsx/pptx (OpenXml), pdf (PdfPig); per-file timeout 10 s, `text_failed` on error; tests with small fixture files of each type – green on Windows and Linux
- [ ] 3.4 Tool class `outlook_mail_save_attachments` (parameters, answer shape, `max_chars`, `text_truncated`) – tests from 3.1 green
- [ ] 3.5 COM adapter: `Attachment.SaveAsFile` on the STA thread to the paths from Core, SECURITY_PROMPT mapping – Outlook test with a PST mail that has a PDF and a docx attachment green
- [ ] 3.6 Packages: `UglyToad.PdfPig`, `DocumentFormat.OpenXml` in `Directory.Packages.props`, reason in the PR – `python3 build/check-licenses.py OutlookMcp.slnx` passes

## 4. Audit and logs

- [ ] 4.1 Tests first: audit entry lists file name, size, path and whether text was extracted; neither audit nor technical log contains attachment text – green

## 5. Safe delete of own appointments

- [ ] 5.1 Tests (Core): `outlook_calendar_delete_safe` refuses a received invitation (other organizer) and an own meeting with only a resource or optional attendee; nothing is deleted in both cases; the existing test for own meetings with attendees stays – green
- [ ] 5.2 Outlook test with the temporary PST: own appointment without attendees is deleted, own meeting with an attendee (`max.muster@example.com`, not sent) is refused and still present – green

## 6. Documentation and decision

- [ ] 6.1 `docs/manual/tools.md` and README: new fields, new tool, allowed folders, note on `last_modified` – manual builds in CI
- [ ] 6.2 `docs/decisions/0024-loeschen-eigener-termine.md` (German): per-tool override «allow» for `outlook_calendar_delete_safe`, alternatives rejected – file present
- [ ] 6.3 `openspec validate --all --strict` green; CI `Build and test (Windows)` and `OpenSpec validate` green on the PR

## Workflow follow-up

- Owner: add the daily planning job's `daten` folder to «Allowed attachment folders», set `outlook_mail_save_attachments` and `outlook_calendar_delete_safe` to allow.
- `openspec archive mail-conversation-attachments` as the last commit of the PR once CI is green.
