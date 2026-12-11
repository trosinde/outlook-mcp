## Why

In mode Ask, **Reject** in the pop-up marks the invitation as handled for good: it is never listed or offered again
(`vacation_handled.outcome = Rejected`). A click on Reject by mistake, or a change of mind, cannot be undone. The only
way out today is to decline in Outlook by hand or to edit `audit.db`. The owner asked for a way to reset rejected
declines (request 2026-12-11).

## What Changes

- The page **Vacation decline** gets a section **Rejected** below the invitations: every invitation the owner
  rejected that still starts in a vacation period and is still open, with organizer, start and subject.
- Each row has **Offer again**. It clears the remembered outcome of that occurrence. The invitation moves back to the
  invitations list at once (it can be declined by hand right there) and the next scan treats it like a new one; in
  mode Ask the pop-up comes again.
- Offer again writes an audit entry (client Vacation decline, mode `offer_again`, result `reset`, approved by the
  user). Nothing is sent to Outlook, so it also works while Read only is on and in every mode.
- The requirement "Reject: the occurrence is not offered again" becomes "not offered again unless the owner chooses
  Offer again".

- Fix (owner report 2026-12-11): after Check now in mode Ask or Automatic the page kept listing invitations the run had
  just declined; Decline on them failed (Outlook had removed them) or would have declined twice. A run now lists only
  what is still open, and a manual Decline never sends twice.

## Out of scope

- Resetting occurrences that failed three times (outcome Failed) or that were declined.
- A reset action on the Log page; the log stays read-only.
- Resetting rejections of MCP client calls (`outlook_calendar_decline` from a client is a single call, nothing is
  remembered).
- Undoing a decline that was already sent.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `vacation-decline`: Reject can be undone with Offer again; the page lists rejected invitations.
- `audit-logging`: Offer again is a helper action and is audited.

## Impact

- Core (tests first): `VacationScan` gets a list `Rejected`; `VacationScanner` fills it instead of dropping rejected
  occurrences; `IVacationHandledStore.ResetRejectedAsync`; `VacationDeclineRunner.OfferAgainAsync` (reset + audit).
- Manager: `VacationDeclineService.OfferAgainAsync`; page section Rejected with Offer again; strings.
- No new package, no schema change of `vacation_handled`.
- Manual (`docs/manual/vacation-decline.md`), CHANGELOG, screenshot of the page.

## Acceptance criteria (spec section 9)

New criterion in `vacation-decline` (Offer again); contributes to "every action is audited".
