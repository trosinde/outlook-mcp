# Tools

The server offers 25 tools. Names follow the specification (section 4) and never change.

## Permissions and approvals

Every call goes through one gate: permission → approval → execution → log.

| Group | Tools | Default |
|---|---|---|
| Read mail | list_accounts, list, list_categories, get, save_attachments² | Allowed |
| Change mail | create_draft, set_category, set_followup, clear_followup | Allowed |
| Send mail | send, reply | Ask |
| Delete mail | delete | Ask |
| Read calendar | list, get, check_availability, suggest_alternative | Allowed |
| Change calendar | create, create_draft_meeting, set_category, update¹ | Allowed |
| Send calendar | create_meeting, cancel, decline | Ask |
| Delete calendar | delete, delete_safe | Ask |

¹ `update` asks as soon as other attendees are affected (your own meeting with attendees, or an invitation from someone else).

² `save_attachments` has its own default **Ask**, because it writes files to disk. It changes nothing in Outlook, so it
stays available in read-only mode. You can set it to Allowed on the page Tools & permissions.

- **Allowed** runs at once. **Ask** opens the approval dialog and a Windows toast; without an answer after 120 seconds
  (configurable) the call ends with `DENIED_BY_USER`. **Blocked** tools are not offered at all.
- **Read only** blocks every tool that changes something; clients receive `notifications/tools/list_changed`.
- **Always allow for this session** applies per tool until the Manager restarts.
- Texts are written as Markdown. Mails are stored as HTML; raw HTML in the input is not taken over. Outlook stores
  appointment texts without HTML, so they are stored as plain text.

## Common rules

| Topic | Rule |
|---|---|
| Dates (input) | ISO 8601. With a time zone (`2026-11-12T09:00+01:00`, `…Z`) it applies; without (`2026-11-12T09:00`, `2026-11-12`) the computer's local time applies. Times that do not exist (daylight saving change) are `INVALID_ARGUMENT`. |
| Dates (output) | Local time with offset, e.g. `2026-11-12T09:00:00+01:00`. Every answer with times names `time_zone` (IANA, e.g. `Europe/Berlin`). |
| Lists | `limit` default 50, maximum 500 (larger values become 500), `offset` to page. `has_more` says whether more items exist. |
| Texts | Mail and appointment bodies come back as Markdown (converted from HTML). |
| Accounts | `account` = id, address or display name from `outlook_mail_list_accounts`. Without it: the default account. Shared mailboxes of other people are hidden. |
| ids | Opaque strings. Only pass them unchanged to other tools. |
| Names | JSON fields in snake_case. Fields without a value are left out. |

## Errors

A failed call returns a tool result with `isError: true` and this content:

```json
{ "error": { "code": "NOT_FOUND", "message": "Mail not found." } }
```

| Code | Meaning |
|---|---|
| `OUTLOOK_NOT_RUNNING` | Classic Outlook is not running (the server never starts it) or the connection was lost. Once Outlook runs, calls work again without a restart. |
| `NEW_OUTLOOK_UNSUPPORTED` | Only the new Outlook is running, or classic Outlook is not installed. |
| `NOT_FOUND` | The item, folder or account does not exist or is hidden from the AI. |
| `INVALID_ARGUMENT` | A parameter is missing, malformed or out of range. |
| `SECURITY_PROMPT` | Outlook shows a security prompt or denied access. |
| `OUTLOOK_BUSY` | Outlook did not answer within 30 seconds (e.g. an open dialog). |
| `DENIED_BY_POLICY` | The tool is blocked in the settings. |
| `DENIED_BY_USER` | The approval was rejected or expired. Nothing was executed. |
| `TARGET_NOT_ALLOWED` | `outlook_mail_save_attachments`: the target folder is not inside an allowed attachment folder, or no folder is allowed. Nothing was written. |

## outlook_mail_list_accounts

No parameters. Answer: a list of

| Field | Content |
|---|---|
| `id` | Account id |
| `name` | Display name |
| `email` | SMTP address, if known |
| `type` | `exchange`, `data_file` (PST), `shared`, `other` |
| `is_default` | Default account |

## outlook_mail_list

| Parameter | Default | Meaning |
|---|---|---|
| `account` | default account | |
| `folder` | `inbox` | `inbox`, `sent`, `drafts`, `deleted`, `junk`, `outbox` or a path such as `Inbox/Projects` (the first part may be a known name, otherwise the path starts at the top folder) |
| `category` | – | Only mails with this category (exact name, case-insensitive). Filtered in Outlook. |
| `unread_only` | `false` | |
| `since`, `until` | – | Received from / before |
| `subject_contains` | – | |
| `from` | – | Sender name or address contains |
| `sort` | `received_desc` | or `received_asc` |
| `limit`, `offset` | 50, 0 | |

Answer: `account`, `folder`, `items[]` (`id`, `subject`, `from{name,address}`, `received`, `is_read`, `categories[]`,
`has_attachments`, `conversation_id`, `last_modified`), `has_more`, `time_zone`.

- `conversation_id`: Outlook's conversation id; replies in the same thread share it. Left out when the item has none.
- `last_modified`: last change of the mail in local time. It changes with **any** change, also when the mail is only
  read or a category is set. Compare it as "something changed", not as "new content".

**The five newest mails of a category:** `category=<name>`, `folder=inbox`, `limit=5`.

## outlook_mail_get

| Parameter | Default | Meaning |
|---|---|---|
| `id` | – (required) | from `outlook_mail_list` |
| `include_body` | `true` | |
| `max_body_chars` | 20000 | longer bodies are cut, `body_truncated: true` |

Answer: `id`, `subject`, `from`, `to[]`, `cc[]`, `received`, `is_read`, `categories[]`, `importance`
(`low`/`normal`/`high`), `conversation_topic`, `conversation_id`, `last_modified`, `attachments[]` (`name`, `size`),
`body` (Markdown), `body_truncated`, `time_zone`.

## outlook_mail_save_attachments (Ask until you allow it)

Saves the attachments of one mail into a local folder and returns their text. The mail is not changed.

| Parameter | Default | Meaning |
|---|---|---|
| `id` | – (required) | from `outlook_mail_list` |
| `target_folder` | – (required) | Absolute local folder at or below an entry of **Settings → Allowed attachment folders**. Created if missing. |
| `names` | all | Only these attachment names (case-insensitive) |
| `extract_text` | `true` | Return the text of supported files |
| `max_chars` | 20000 | Longest text per file (1 to 200000); longer texts are cut, `text_truncated: true` |

Answer: `id`, `target_folder` (resolved full path), `attachments[]` (`name`, `path`, `size`, `text`, `text_truncated`,
`skipped_reason`).

- Text comes from `.txt`, `.md`, `.csv`, `.docx`, `.xlsx`, `.pptx` and `.pdf`. Other files are saved with `text: null`.
  No Office program is started and no macro runs; scanned PDFs without a text layer give no text.
- `skipped_reason`: `too_large` (over 25 MB, not saved), `not_found` (a name in `names` is not attached),
  `text_failed` (saved, but the text could not be read).
- File names are reduced to a plain name (no path parts, no device names such as `CON`). An existing file is never
  overwritten: the new one is saved as `offer (2).pdf`.
- The folder is checked after resolving `..`, links and junctions. Network paths are refused. With an empty list of
  allowed folders every call ends with `TARGET_NOT_ALLOWED`.
- The audit log names each file, its size, path and whether text was extracted, never the text.

## outlook_mail_list_categories

| Parameter | Default | Meaning |
|---|---|---|
| `account` | default account | |
| `include_counts` | `false` | Number of mails per category in the folder |
| `folder` | `inbox` | Folder for the counts and for categories outside the master list |

Answer: `account`, `folder`, `categories[]` with `name`, `color` (`red`, `orange`, … `dark_maroon`, `none`),
`shortcut_key` (`Ctrl+F2` … `Ctrl+F12`), `in_master_list`, `count` (only with `include_counts`). Categories that exist
only on mails appear with `in_master_list: false`.

## outlook_calendar_list

| Parameter | Default | Meaning |
|---|---|---|
| `account` | default account | |
| `start` | now | |
| `end` | `start` + 7 days | at most 366 days after `start` |
| `calendar` | default calendar | Path of a calendar folder |
| `limit`, `offset` | 50, 0 | |

Answer: `account`, `items[]` (`id`, `subject`, `start`, `end`, `all_day`, `location`, `organizer`, `is_meeting`,
`is_recurring`, `busy_status`, `categories[]`), `has_more`, `time_zone`. Every occurrence of a series is its own item
with its own id. `busy_status`: `free`, `tentative`, `busy`, `out_of_office`, `working_elsewhere`.

## outlook_calendar_get

| Parameter | Default | Meaning |
|---|---|---|
| `id` | – (required) | from `outlook_calendar_list`, also for single occurrences |
| `max_body_chars` | 20000 | |

Answer: `appointment` (as in the list), `attendees[]` (`name`, `address`, `type`: `required`/`optional`/`resource`,
`response`: `none`/`organizer`/`tentative`/`accepted`/`declined`/`not_responded`), `body`, `body_truncated`,
`time_zone`.

## outlook_calendar_check_availability

| Parameter | Default | Meaning |
|---|---|---|
| `attendees` | – (required) | 1 to 20 addresses |
| `start`, `end` | – (required) | at most 31 days |
| `interval_minutes` | 30 | 5 to 240 |

Answer: `start`, `end`, `attendees[]` (`attendee`, `resolved`, `free_in_window`, `busy[]` with `start`, `end`,
`status`), `time_zone`. Free/busy data comes from Exchange; `resolved: false` means the address is unknown or has no
published data.

## outlook_calendar_suggest_alternative

| Parameter | Default | Meaning |
|---|---|---|
| `duration_minutes` | – (required) | 1 to 1440 |
| `start` | now | |
| `end` | `start` + 7 days | at most 31 days |
| `attendees` | – | more people (needs free/busy data) |
| `max_suggestions` | 5 | 1 to 20 |
| `workday_start`, `workday_end` | `08:00`, `18:00` | Monday to Friday |

Answer: `duration_minutes`, `attendees[]`, `suggestions[]` (`start`, `end`), `time_zone`. Suggestions start on a full
quarter hour, do not overlap and respect your own calendar and the free/busy times of all people. `free` and
`working_elsewhere` do not block; `tentative`, `busy` and `out_of_office` do. Unknown people give `NOT_FOUND`.

## outlook_mail_create_draft

| Parameter | Default | Meaning |
|---|---|---|
| `account` | default account | ignored with `reply_to_id` |
| `to`, `cc`, `bcc` | – | Addresses |
| `subject` | – | ignored with `reply_to_id` |
| `body` | – | Markdown |
| `reply_to_id` | – | Draft as a reply: recipients, reply subject and history from the original mail; `body` is placed above the history |
| `reply_all` | `false` | with `reply_to_id`: reply to all |

Answer: `id`, `saved: "drafts"`, `reply_to_id`. Nothing is sent.

## outlook_mail_set_category

`id`, `add[]`, `remove[]` (at least one). Answer: `id`, `categories[]` after the change.

## outlook_mail_set_followup / outlook_mail_clear_followup

`set_followup`: `id`, `due` = `today`, `tomorrow`, `this_week`, `next_week`, `no_date` (default) or `yyyy-MM-dd`.
`clear_followup`: `id`.

## outlook_mail_send (Ask)

`to[]` (required), `subject` (required), `body` (Markdown), `cc[]`, `bcc[]`, `account` (own Exchange accounts only;
data files and other people's mailboxes → `INVALID_ARGUMENT`). Answer: `sent: true`, `from`.

## outlook_mail_reply (Ask)

`id`, `body` (Markdown, above the history), `reply_all` (default `false`). Answer: `sent: true`, `reply_to`.

## outlook_mail_delete (Ask)

`id`. Moves the mail to Deleted Items. Answer: `deleted: true`, `moved_to: "deleted"`.

## outlook_calendar_create

| Parameter | Default | Meaning |
|---|---|---|
| `subject`, `start`, `end` | – (required) | ISO 8601, `end` after `start` |
| `all_day` | `false` | |
| `location`, `body` | – | `body` as Markdown, stored as text |
| `busy_status` | `busy` | `free`, `tentative`, `busy`, `out_of_office`, `working_elsewhere` |
| `categories[]` | – | |
| `reminder_minutes` | Outlook default | 0 to 40320 |
| `account`, `calendar` | default account / calendar | |

Your own appointment without attendees. Answer: `id`, `subject`, `start`, `end`, `sent: false`.

## outlook_calendar_create_draft_meeting / outlook_calendar_create_meeting (Ask)

Like `create`, plus `attendees[]` (required) and `optional_attendees[]`. `create_draft_meeting` saves without sending
invitations; `create_meeting` sends them (`sent: true`).

## outlook_calendar_set_category

`id`, `add[]`, `remove[]`. Answer: `id`, `categories[]`.

## outlook_calendar_update (Ask when attendees are affected)

`id` and at least one of `subject`, `start`, `end`, `location`, `body`, `busy_status`. Only `start` moves the
appointment and keeps its duration. Only the organizer can change a meeting; attendees receive the update. Answer:
`id`, `updated: true`, `attendees_notified`.

## outlook_calendar_cancel (Ask)

`id`, `message`. Organizer only: sends the cancellation to everyone and removes the meeting. Otherwise
`INVALID_ARGUMENT` pointing to `decline`.

## outlook_calendar_decline (Ask)

`id`, `message`, `send_response` (default `true`). Only for invitations from others; removes the appointment.
Otherwise `INVALID_ARGUMENT` pointing to `cancel`.

## outlook_calendar_delete (Ask)

`id`. Deletes without notifying anyone. For meetings prefer `cancel` or `decline`.

## outlook_calendar_delete_safe (Ask)

`id`. Deletes only your own appointments without other attendees. For meetings with attendees nothing is deleted:
`INVALID_ARGUMENT` pointing to `cancel` or `decline`.
