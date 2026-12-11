## Context

The helper remembers every handled occurrence in the table `vacation_handled` of `audit.db` (key: occurrence id and
start, design D6 of `add-vacation-decline`). The scanner reads the calendar, and for every invitation in a vacation
period it skips the occurrence as soon as `outcome` is set (Declined, Rejected, Failed). The table holds no subject or
organizer. The audit log does, but it is a log, not a list of open items. Its entries are deleted by retention and
are not tied to `vacation_handled`.

## Goals / Non-Goals

**Goals:**
- Show rejected occurrences with live data from Outlook and let the owner undo the rejection.
- Keep the scanner the only place that decides what is a candidate.

**Non-Goals:**
- Any change to the table layout or to retention.
- Undo for Declined or Failed.

## Decisions

### D1 Rejected list comes from the scan

The scanner already reads each invitation in a vacation period and the remembered state before it skips one. Instead of
`continue` for `outcome = Rejected`, it adds the occurrence to a new list `VacationScan.Rejected`. It applies the same
checks as for candidates (organizer someone else, not declined in Outlook, not cancelled, inside the look-ahead).
Declined and Failed are still skipped silently.

Alternatives:
- *Read rejections from the audit log* (client Vacation decline, result `denied_by_user`). The audit log has the subject,
  but the entry is lost after the retention period and shows meetings that were since cancelled or moved. A reset
  from the log also needs id and start, which the log does not store. Rejected.
- *Store subject and organizer in `vacation_handled`.* This needs a schema migration and keeps a second copy of meeting
  data next to the audit log, which can get stale. Rejected.
- *Reset button on the Log page* (option A, offered to the owner). The owner chose the vacation page (option B).

### D2 Reset clears the row

`IVacationHandledStore.ResetRejectedAsync(id, start)` deletes the row of the occurrence. This clears the outcome, the failure
count, `last_asked_utc` and `reported`. After the reset the occurrence is exactly "never handled". In mode Ask the next
scan asks again the same day, and in Report only it is reported again. The owner expects both after an explicit
Offer again.

Alternative: set only `outcome = NULL`. `last_asked_utc` would then suppress the pop-up until the next day, and that
would look as if Offer again had done nothing. Rejected.

The store only resets rows whose outcome is `Rejected`; other rows stay. That way a stale page cannot undo a decline.

### D3 Runner owns reset and audit

`VacationDeclineRunner.OfferAgainAsync(candidate)` calls `ResetRejectedAsync` and writes the audit entry with the existing
`AuditAsync` (mode `offer_again`, result `reset`, `ApprovalSource.User`, no settings, so no `text_edited`/`template`).
That keeps all audit writing of the helper in one Core class, so tests run in WSL. The service runs it under the same
lock as scans and manual declines, so it never overlaps a run.

Offer again is not checked against Read only: it changes only local state. Decline stays blocked by Read only, as before.

### D4 Page

Below "Invitations" a section "Rejected" (hidden when empty) lists organizer · start, subject and a button
"Offer again". On success the page removes the row and adds a candidate row with the template text and state Open, so
the owner can decline it by hand at once, without waiting for a scan. It does not start a scan. The result line says
"'<subject>' will be offered again." The layout follows the candidate rows of artboard 11. The section is an addition
to the UI proposal and is recorded in `docs/ui-proposal/README.md`.

## Risks / Trade-offs

- [The section appears only after a check, because it comes from the scan] → The service scans 30 s after start and at
  every interval, and Check now fills it at once. The page text says so when the list is empty.
- [A wrong click on Offer again in mode Automatic declines at the next scan] → That matches what the mode means. The
  manual says so, and the audit log records both steps.
- [Scan lists one more kind of item] → No extra Outlook call. The rejected occurrence was already read before it was
  skipped.

## Migration Plan

No migration. Existing Rejected rows show up in the new section at the first scan after the update. Rollback: older
versions ignore nothing new. A row deleted by Offer again is simply a new candidate for them too.
