## Context

The Manager is the single process per user that owns the COM connection (STA thread, watchdog), the policy engine,
the approval service and the audit log. MCP tools reach Outlook only through it. A background helper fits there; a
second app would need its own Outlook connection, its own approvals and its own log.

## Goals / Non-Goals

Goals: decline invitations from others during the owner's vacation, reliably and visibly, never touching his own
appointments; show Outlook health in the tray. Non-goals: mail auto-replies, other people's calendars, AI-written
texts.

## Decisions

### D1 Helper inside the Manager, on the same stores
`VacationDeclineService` (Manager, hosted background service) calls the adapter's `ICalendarStore.ListAsync`,
`GetAsync` and `ICalendarWriter.DeclineAsync` directly – the same calls the MCP tools use, not via MCP. All logic that
decides (rules, periods, candidates, template, de-duplication) lives in Core (`OutlookMcp.Core/Vacation/`) and is
tested with the fake adapter; the service only schedules and wires.

### D2 Vacation detection: rules, any match
A rule is `{ category | tag, all_day_only, out_of_office_only }`:
- `category`: an Outlook category name on the appointment (case-insensitive, exact). Default rule: category `Ferien`.
- `tag`: a text that must occur in subject or body (case-insensitive), e.g. `#ferien`, `[OOO]`.
- `all_day_only`, `out_of_office_only`: optional extra conditions so that "Ferien" in a normal meeting title does not
  count.
Only appointments where the user is the organizer and that have no other attendees count as own vacation entries.
Overlapping or touching vacation entries are merged into one period, and so are periods separated only by a
weekend (Mon–Fri and the next Mon–Fri become one period), so {vacation_end} and {return_date} are right.
Alternative: one fixed tag – rejected, the owner wants it flexible; a regex – rejected, too error-prone for a setting.

### D3 Candidates
An occurrence is a candidate when all hold: it is a meeting; the user is not the organizer; its start lies inside a
vacation period (an occurrence that only ends inside the period is not declined: it started before the vacation);
the user's response is not already "declined"; it lies within the look-ahead (default 90 days, 7–366); it is in the
default calendar of a visible account; it was not handled before (D6). Each occurrence of a series is its own
candidate and is declined alone, never the whole series.

### D4 Modes
| Mode | Behaviour |
|---|---|
| Off (default) | nothing is scanned |
| Report only | candidates are listed on the page and in the tray; nothing is sent |
| Ask | per candidate the approval pop-up and a toast; the decline text is editable; Approve sends, Reject marks it as handled, timeout leaves it for the next scan (at most one pop-up per candidate and day) |
| Automatic | declines without asking |
Read only switches every mode except Off to Report only. The helper has its own mode, independent of the level of
`outlook_calendar_decline` for MCP clients: an AI client and the owner's own rule are different risks.

### D5 Template
Placeholders: `{organizer}` (display name), `{organizer_first_name}` (first word of it), `{subject}`, `{start}`
(local date and time), `{vacation_start}`, `{vacation_end}` (dates of the merged period), `{return_date}` (first
weekday after the period), `{my_name}` (display name of the account), `{invitation_excerpt}` (first 300 characters
of the invitation text as plain text). Unknown placeholders stay as written and the page warns. Default text (owner's
wording, German because it goes to his colleagues; editable):

```
Hallo {organizer_first_name},

vielen Dank für die Einladung zu «{subject}» am {start}. Leider kann ich den Termin nicht wahrnehmen,
da ich vom {vacation_start} bis {vacation_end} in den Ferien bin.

Falls ich vorab etwas zum Termin klären kann, lass es mich gerne wissen. Ab {return_date} bin ich wieder da.

Viele Grüsse
{my_name}
```

The decline is sent with `DeclineAsync(id, text, sendResponse: true)`; Outlook puts the text into the response.

### D6 De-duplication
Handled occurrences (declined, rejected by the owner, failed three times) are kept in `audit.db` table
`vacation_handled` (occurrence id + start, outcome, time), so a restart never declines or asks twice. Entries older
than the occurrence's start are removed with the audit retention.

### D7 Scan schedule
Every 15 minutes (5–240), plus once 30 seconds after start and right after the vacation settings or a vacation entry
changed (detected at the next scan, no Outlook events). A scan never runs while Outlook is not reachable or a
security prompt is open; it waits for the next interval. Scans never run in parallel.

### D8 Outlook health
`AdapterStatus` gets plain states: `NotInstalled` (no Outlook CLSID under HKCR, read only), `NotRunning`
(no `OUTLOOK.EXE` of the user), `NewOutlookOnly` (`olk.exe` runs, `OUTLOOK.EXE` not), `SecurityPrompt`
(watchdog sees the prompt), `NoProfile`, `Ready`. The Manager polls every 30 s (never starts Outlook). Tray: red for
every state but Ready, yellow for open approvals when Ready, green otherwise; the status line names the state, e.g.
"Outlook is not running". The overview hints of artboard 10 use the same states.

### D9 Audit
Each action of the helper is an audit entry: client `Vacation decline`, tool `outlook_calendar_decline`, parameters
`subject`, `organizer`, `start`, `mode` (`automatic` | `approved`), `text_edited` (bool), `template` (`default` |
`custom`); result OK or error code; approver as for tools. Report-only findings and the owner's Reject are logged with
result `reported` / `DENIED_BY_USER`. The decline text is not stored (like mail bodies).

## Risks / Trade-offs

- Wrong rule → declines a meeting the owner wanted. Mitigation: default mode Off, Report only to try rules first,
  page shows the found periods and candidates before switching to Automatic, only invitations of others.
- Declining sends mail on the owner's behalf → Outlook security prompt possible; reported as SECURITY_PROMPT and
  retried at the next scan.
- Polling every 15 min costs little (one calendar query over the look-ahead).
