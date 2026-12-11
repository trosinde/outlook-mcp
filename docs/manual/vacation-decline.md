# Vacation decline

The Manager can decline invitations of other people that start during your vacation, with a polite text that refers
to the invitation. It runs in the background as long as the Manager runs; no MCP client is needed. **Your own
appointments and meetings are never touched.** It is off until you switch it on.

Open the page with **Vacation decline…** in the tray menu.

![Page Vacation decline: mode, rules, template, vacation found, invitations, preview and last declines](images/vacation-page.png)

## How vacation is detected

An own appointment without other attendees counts as vacation as soon as a rule matches. A rule is either

- a **Category**: the Outlook category name on the appointment (exact, upper and lower case do not matter), or
- a **Tag in subject/text**: a text that occurs in the subject or the text of the appointment, for example `#ferien`
  or `[OOO]`.

Each rule can also require **all-day only** and/or **only "Out of office"**, so that a normal meeting called
"Ferienplanung" does not count. The default rule is the category `Ferien`.

Vacation entries that overlap, touch each other or are separated only by a weekend form one period. Example: Monday
to Friday of one week and Monday to Friday of the next is one period, and the return date is the Monday after.

The page lists the periods found under **Vacation found**.

## Which invitations are declined

An invitation is declined when all of this holds:

- someone else organized it (never your own meetings),
- it **starts** inside a vacation period (a meeting that started before your vacation is left alone),
- you have not declined it already,
- the organizer has not cancelled it ("Canceled: …" entries are left alone),
- it lies within the **look ahead** (default 90 days),
- it is in the default calendar of an account that is visible in the settings,
- the helper did not handle it before.

For a series, each occurrence in your vacation is declined on its own; the other occurrences stay as they are.

## Modes

| Mode | What happens |
|---|---|
| **Off** (default) | Nothing is checked. |
| **Report only** | Invitations are listed on the page and written to the audit log once, nothing is sent. Use it to try your rules. |
| **Ask** | For each invitation a pop-up and a Windows toast appear. The decline text in the pop-up can be edited. **Send decline** sends the text as shown, **Reject** keeps the invitation and does not ask again (see [Offer a rejected invitation again](#offer-a-rejected-invitation-again)). Without an answer (or when you close the pop-up) it asks again the next day. The toast has **Decline**, **Edit text** (brings the pop-up to the front) and **Reject**. |
| **Automatic** | Declines without asking. |

![Pop-up of mode Ask with the editable decline text](images/vacation-approval.png)

While **Read only** is on, every mode except Off only reports. The helper has its own mode; the level of
`outlook_calendar_decline` for MCP clients does not change it.

## When it checks

30 seconds after the Manager starts, then every 15 minutes (5, 15 or 60 on the page; 5 to 240 in `settings.json`),
right after you save the page, and when you click **Check now**. A check is skipped while Outlook is closed, only the
new Outlook runs or Outlook shows its security prompt; the next check runs normally once Outlook is back. The helper
never starts Outlook.

**Check now** shows what happens: a progress bar with the number of appointments read and how many of them match a
vacation rule, then the invitations in your vacation being checked (n of m) and handled. At the end a line says what
it found, for example “Checked at 19:41: 214 appointments read, 2 match a vacation rule, 1 vacation period,
3 invitations of others in them”, followed by what was declined or reported. If no appointment matches a rule, it
says so – check the category or tag of your vacation entries. In mode **Off**, **Check now** still lists the periods
and invitations it finds, but declines nothing. If Outlook is not ready, the line says why.

**Check now** saves the page first, so it always runs with the mode and rules you see.

### Decline by hand

Every invitation in the list shows the decline it would get: click **Text** to see it and change it for this
invitation only. **Decline** sends it now, **Decline all** sends all of them, one after the other. This works in every
mode – also in **Off** or **Report only**, if you want to confirm each decline yourself – and counts as approved by
you. A declined invitation leaves the list and appears under the last declines. With **Read only** on, both buttons are
disabled.

### Offer a rejected invitation again

Invitations you rejected in the pop-up are listed under **Rejected by you** after a check, as long as they still
start in your vacation and are not cancelled. **Offer again** forgets the rejection: the invitation moves back to the
list above, where you can decline it by hand, and the next check handles it like a new one – in mode **Ask** the
pop-up comes again, in **Automatic** it is declined. Offer again sends nothing, so it also works with **Read only**
on. The log shows it with mode `offer_again` and result `reset`.

## Decline template

The text comes from a template with placeholders. Click a placeholder below the text box to insert it at the cursor.
**Restore default** brings back the default text.

| Placeholder | Becomes |
|---|---|
| `{organizer}` | Display name of the organizer |
| `{organizer_first_name}`, `{organizer_last_name}` | First and last name of the organizer |
| `{subject}` | Subject of the invitation |
| `{start}` | Start of the invitation, e.g. `14.07.2027 10:00` |
| `{vacation_start}`, `{vacation_end}` | First and last day of the vacation period |
| `{return_date}` | First weekday after the vacation |
| `{my_name}` | Your first and last name, e.g. `Erika Beispiel` |
| `{my_first_name}`, `{my_last_name}` | Your first or last name, e.g. for a signature with the first name only |
| `{invitation_excerpt}` | The first 300 characters of the invitation text |

First and last names come from your company's address book (Exchange), whatever the display name looks like – also
for names like "Muster Max Department". For organizers outside the address book (external senders) they are guessed:
"Muster, Max" by the comma, a mail address "max.muster@…" by its parts, otherwise the first and the last word. Check
the text under **Text** before you decline an external invitation.

Unknown placeholders stay in the text as written; the page warns about them. **Preview** shows the text for the
first invitation found.

## Tray menu and log

The tray menu shows the mode, the time of the last check and the number of declines today. **Vacation decline on**
switches the helper on (in its last mode, the first time **Report only**) or off. **Recent declines** opens the page,
which lists the last declines from the audit log.

Every action of the helper is in the audit log with client `Vacation decline`, tool `outlook_calendar_decline`,
subject, organizer, start, mode (`automatic`, `approved`, `report_only` or `ask`), whether the text was edited and
whether the default or an own template was used. **The decline text itself is not stored.** Invitations it handled
are remembered in the audit database, so it never declines or asks twice, also after a restart.

## Settings

The page saves to the section `vacation_decline` of `settings.json`:

| Key | Default | Meaning |
|---|---|---|
| `mode` | `off` | `off`, `report_only`, `ask` or `automatic` |
| `rules` | category `Ferien` | List of `{ "kind": "category" \| "tag", "value": "…", "all_day_only": false, "out_of_office_only": false }` |
| `look_ahead_days` | `90` | 7 to 366 |
| `interval_minutes` | `15` | 5 to 240 |
| `template` | – | Own template; missing means the default text |
