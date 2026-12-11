## Why

Owner test of 0.5.1/0.5.2 (2026-12-11, screenshot):
- `{organizer_first_name}` took the first word of the display name. In the owner's company display names read
  "Last First Department", so "Hi Solazzo," came out instead of the first name.
- `{my_name}` showed the mail address: Outlook names the primary mailbox store after the address.
- Meetings the organizer had cancelled ("Abgesagt: …", "Canceled: …") were listed as invitations to decline.

The owner asked whether first and last name can be found reliably and wants to choose his first name too.

## What Changes

- First and last name come from the Exchange address book (the fields IT maintains), for the organizer and for the
  mailbox owner. Only when the address book has no entry (external organizer, not Exchange) the name is guessed:
  "Muster, Max" by the comma, a mail address "max.muster@…" by its parts, else first/last word.
- New placeholders `{organizer_last_name}`, `{my_first_name}`, `{my_last_name}`; `{my_name}` becomes "First Last"
  and never a mail address.
- Meetings the organizer cancelled are not candidates.

Owner approval 2026-12-11 ("ja").

## Capabilities

### Modified Capabilities
- `vacation-decline`: names from the address book, new placeholders, cancelled meetings excluded.

## Impact

- Core (tests first): `PersonName`; `MailAccount.Owner`, `CalendarItem.OrganizerName` and `IsCanceled`;
  `DeclineTemplate` placeholders and fallbacks; scanner skips cancelled meetings.
- COM adapter: `AddressEntry.GetExchangeUser()` for organizer (`GetOrganizer`) and account user (`CurrentUser`);
  `MeetingStatus` 5 or 7 = cancelled. Not testable in CI; checked by the owner.
- Fake adapter: names and cancelled flag for tests.
