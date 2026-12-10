## Why

The owner gets meeting invitations for days he is on vacation and declines them by hand. The Manager already runs in
the tray, holds the Outlook connection and has approvals and an audit log, so it can do this in the background: find
his own vacation entries, find invitations from others in those periods and decline them with a polite, editable text.
At the same time the tray shall show whether Outlook is installed, running and reachable – today it shows only
green (ready) and yellow (approval), the red state required by the `ui` spec is missing.

## What Changes

- **New background helper "Vacation decline"** inside the Manager (no second app, no MCP round trip). It scans the
  calendar regularly and declines invitations from others that fall into the owner's vacation.
- **Vacation detection by rules** (any rule matches): an Outlook category (default `Ferien`), tags in subject or body
  (e.g. `#ferien`, `[OOO]`), each optionally limited to all-day and/or busy status "out of office".
- **Decline template** with placeholders ({organizer}, {subject}, {start}, {vacation_start}, {vacation_end},
  {return_date}, {my_name}, {invitation_excerpt}); a default text in the owner's style, editable in the settings.
- **Four modes**: Off (default), Report only, Ask (pop-up and toast; the decline text can be edited before sending),
  Automatic. Read only always behaves like Report only.
- **Every decline is logged** in the audit log with "Vacation decline" as client, whether automatic or approved,
  and whether the text was edited; the decline text itself is not stored.
- **Outlook health check**: installed, running, only the new Outlook, reachable, security prompt open – checked at
  start and every 30 seconds; the tray icon turns red and the status line says what is wrong in plain words.
- **Tray**: status line for the helper (on/off, last check, declined today), switch "Vacation decline on/off",
  entry "Recent declines".
- **New page "Vacation decline"** in the window (artboard 11) and the approval pop-up with editable text
  (artboard 12) in the UI proposal.

## Capabilities

### New Capabilities
- `vacation-decline`: detection rules, scan, candidates, modes, template, approval with editable text, de-duplication.

### Modified Capabilities
- `outlook-adapter`: health check with plain-language states.
- `ui`: navigation gets the page "Vacation decline"; tray shows Outlook health and the helper.
- `audit-logging`: helper actions are audited.
- `configuration`: settings of the helper.

## Impact

- Core: rule matcher, period merger, candidate finder, template renderer, scheduler logic, de-duplication store,
  health evaluation – all testable with the fake adapter.
- COM adapter: `GetStatusAsync` extended (installed / running / new Outlook / reachable / prompt); reads only
  (registry read of the Outlook CLSID under HKCR, process list), never starts Outlook.
- Manager: background service, tray items, approval window variant with editable text.
- No new package.

## Out of scope

- Declining invitations that arrive by mail but are not yet in the calendar (Outlook puts them there tentatively;
  they are covered once they are).
- Answering or forwarding mails during vacation (Outlook's automatic replies do that).
- Other calendars than the default calendar of visible accounts.

## Acceptance criteria (spec section 9)

New criteria in `vacation-decline`; contributes to "Tray shows status".
