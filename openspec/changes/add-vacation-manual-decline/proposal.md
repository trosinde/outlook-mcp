## Why

The owner installed the release, set the page to decline automatically and clicked **Check now**. The check found
several invitations but declined none. Cause: the page applies mode and rules only on **Save**, and Check now ran
with the saved mode (Off). He also wants to see each match with the decline it would get and confirm it himself
("ja ist gut, ja ist gut"), not only through the modes.

## What Changes

- **Check now** saves the page first, so the check runs with the mode and rules shown on the page.
- Every listed invitation shows the decline text it would get (from the template, editable per invitation) and a
  **Decline** button; **Decline all** declines the whole list. This works in every mode, counts as approved by the
  user, and is refused while Read only is on.
- A declined invitation leaves the list; the audit entry has mode `manual`, no text.

Owner request 2026-12-11 (voice).

## Capabilities

### Modified Capabilities
- `vacation-decline`: Check now uses the page; manual decline per invitation and for all.

## Impact

- Core (tests first): `VacationDeclineRunner.DeclineOneAsync`.
- Manager: `VacationDeclineService.DeclineOneAsync`, candidate rows with text and buttons, Check now saves.
