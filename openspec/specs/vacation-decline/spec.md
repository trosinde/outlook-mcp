# vacation-decline Specification

## Purpose
Background helper in the Manager that declines invitations of others starting in the owner's vacation, with rules, modes, an editable template and an audit trail (change add-vacation-decline, decision 0021).

## Requirements

### Requirement: Vacation entries by rules

The manager SHALL treat an appointment as a vacation entry when the user is its organizer, it has no other attendees and at least one configured rule matches. A rule SHALL match by Outlook category (exact name, case-insensitive) or by a tag contained in subject or body (case-insensitive), optionally only for all-day appointments and/or busy status out of office. The default rule SHALL be the category Ferien.

#### Scenario: Category
- **WHEN** the user has an all-day appointment "Sommer" with category Ferien from 2027-07-12 to 2027-07-23
- **THEN** 2027-07-12 to 2027-07-23 is a vacation period

#### Scenario: Tag with extra condition
- **WHEN** a rule has the tag #ferien and all-day only, and a one-hour meeting is titled "Planung #ferien"
- **THEN** the meeting is not a vacation entry

### Requirement: Vacation periods are merged

Overlapping, touching and weekend-separated vacation entries SHALL form one period.

#### Scenario: Two weeks across a weekend
- **WHEN** vacation entries cover Monday to Friday of one week and Monday to Friday of the next
- **THEN** there is one period from the first Monday to the second Friday and the return date is the Monday after

### Requirement: Only invitations of others are declined

A candidate SHALL be a meeting occurrence that starts inside a vacation period, whose organizer is someone else, that the user has not declined yet, that lies within the look-ahead (default 90 days, 7 to 366) and in the default calendar of a visible account, and that was not handled before. Own appointments, own meetings and occurrences that only end inside the period SHALL never be candidates. Occurrences of a series SHALL be declined one by one, never the whole series.

#### Scenario: Own meeting
- **WHEN** the user organizes a meeting during his vacation
- **THEN** it is not declined and not reported

#### Scenario: Series
- **WHEN** a weekly series of someone else has two occurrences in the vacation
- **THEN** exactly those two occurrences are declined and the other occurrences stay accepted

### Requirement: Modes of the helper

The helper SHALL have the modes Off (default), Report only, Ask and Automatic, independent of the level of outlook_calendar_decline for MCP clients. Report only SHALL list candidates without sending. Ask SHALL show the approval pop-up and a toast per candidate. Automatic SHALL decline without asking. While Read only is on, every mode except Off SHALL behave like Report only.

#### Scenario: Read only wins
- **WHEN** the mode is Automatic and Read only is switched on
- **THEN** candidates are reported and nothing is declined

### Requirement: Editable decline text on approval

In mode Ask the pop-up SHALL show the invitation (organizer, subject, start, vacation period) and the rendered decline text in an editable field. Approve SHALL send the text as shown, Reject SHALL mark the occurrence as handled without sending, and a timeout SHALL leave it for a later scan with at most one pop-up per occurrence and day. A rejected occurrence SHALL not be offered again unless the owner chooses Offer again for it.

#### Scenario: Edited text
- **WHEN** the user changes the text in the pop-up and clicks Approve
- **THEN** the decline response contains the changed text and the audit entry has text_edited true

#### Scenario: Reject
- **WHEN** the user clicks Reject
- **THEN** nothing is sent and the occurrence is not offered again

### Requirement: Decline template

The decline text SHALL come from a template in the settings with the placeholders {organizer}, {organizer_first_name}, {organizer_last_name}, {subject}, {start}, {vacation_start}, {vacation_end}, {return_date}, {my_name}, {my_first_name}, {my_last_name} and {invitation_excerpt}. A default template in the owner's wording SHALL be present and editable; "Restore default" SHALL bring it back. Unknown placeholders SHALL stay as written and the page SHALL warn about them.

#### Scenario: Placeholders
- **WHEN** Max Muster invites to "Review" on 2027-07-14 10:00 and the vacation lasts 2027-07-12 to 2027-07-23
- **THEN** the text names Max, "Review", 14.07.2027 10:00, 12.07.2027 to 23.07.2027 and return 26.07.2027

### Requirement: Cancelled meetings are skipped

A meeting the organizer has cancelled SHALL never be a candidate: it is not listed, reported or declined.

#### Scenario: Cancelled by the organizer
- **WHEN** the organizer cancelled a meeting in the vacation and Outlook still shows it as "Canceled: …"
- **THEN** it is not listed, not reported and not declined

### Requirement: Names in the decline text

First and last names SHALL come from the Exchange address book for the organizer and for the mailbox owner; only without an address book entry SHALL they be guessed from the display name ("Muster, Max" by the comma, a mail address by its parts, else first and last word). {my_name} SHALL be first and last name and never a mail address.

#### Scenario: Display name "Last First Department"
- **WHEN** the organizer's display name is "Muster Max Abteilung" and the address book knows first name Max and last name Muster
- **THEN** {organizer_first_name} is Max and {organizer_last_name} is Muster

#### Scenario: Own name
- **WHEN** Outlook names the mailbox after its mail address and the address book knows the owner as Erika Beispiel
- **THEN** {my_name} is "Erika Beispiel", {my_first_name} is Erika and {my_last_name} is Beispiel

### Requirement: No double handling

Handled occurrences (declined, rejected, failed three times) SHALL be remembered in the audit database so that a restart never declines or asks twice.

#### Scenario: Restart
- **WHEN** an occurrence was declined and the manager restarts
- **THEN** the next scan neither declines nor reports it again

### Requirement: Regular scan without disturbing Outlook

The helper SHALL scan 30 seconds after start and then every 15 minutes (5 to 240), never in parallel, and SHALL skip a scan while Outlook is not reachable or a security prompt is open. It SHALL never start Outlook.

#### Scenario: Outlook closed
- **WHEN** Outlook is closed at the time of a scan
- **THEN** the scan is skipped, nothing is logged as error, and the next scan runs normally once Outlook is back

### Requirement: Check now shows progress

While a check runs, the page SHALL show a progress bar with the appointments read and how many match a vacation rule, then the invitations in the vacation checked and handled as n of m. Check now SHALL be disabled until the check ends.

#### Scenario: Long calendar
- **WHEN** the user clicks Check now
- **THEN** the progress bar and the counts appear at once and update until the check ends

### Requirement: Check now reports its result

After a check the page SHALL show a result line with the counts and what was declined, reported, rejected or failed, or why the check did not run. If no appointment matched a rule, the line SHALL say so.

#### Scenario: No rule matches
- **WHEN** no appointment carries the category or tag of a rule
- **THEN** the result line says that no appointment matched a vacation rule

### Requirement: Check now in mode Off acts on nothing

In mode Off, Check now SHALL scan and list periods and invitations but SHALL decline, report and record nothing.

#### Scenario: Try rules first
- **WHEN** the mode is Off and the user clicks Check now
- **THEN** the page lists the vacation periods and invitations it found, the result line says that nothing was declined, and the audit log has no new entry

### Requirement: Check now uses the page

Check now SHALL save the page first and SHALL run with the mode, rules and template shown on the page.

#### Scenario: Mode changed, not saved
- **WHEN** the user selects Automatic on the page and clicks Check now without Save
- **THEN** the settings are saved and the check declines the invitations it finds

### Requirement: Manual decline from the page

Every listed invitation SHALL show the decline text it would get, editable per invitation, and a Decline button; Decline all SHALL decline every listed invitation with its text. Manual declines SHALL work in every mode, SHALL count as approved by the user, SHALL write an audit entry with mode manual and without the text, and SHALL be refused while Read only is on. A declined invitation SHALL leave the list and SHALL not be listed again.

#### Scenario: Confirm one by one
- **WHEN** the mode is Off, Check now lists three invitations and the user clicks Decline on the first
- **THEN** that invitation is declined with the text shown, leaves the list, and the other two stay

#### Scenario: Read only
- **WHEN** Read only is on
- **THEN** Decline and Decline all are disabled and nothing is sent

### Requirement: Rejected invitations are listed

After a check the page SHALL list, in a section Rejected, every occurrence the owner rejected that would otherwise be a candidate, with organizer, start and subject. Occurrences that were declined or failed three times SHALL not be listed there.

#### Scenario: Cancelled after the rejection
- **WHEN** the organizer cancels a meeting the owner had rejected
- **THEN** it is not listed in Rejected

### Requirement: Offer a rejected invitation again

Each row in Rejected SHALL have Offer again. Offer again SHALL forget the rejection of that occurrence, move it to the listed invitations at once and let the next scan handle it like an occurrence never handled before. It SHALL send nothing to Outlook and SHALL work in every mode and while Read only is on.

#### Scenario: Rejected by mistake
- **WHEN** the owner clicked Reject in the pop-up for "Review" and then clicks Offer again for it on the page
- **THEN** "Review" leaves the section Rejected, appears in the invitations with its decline text and a Decline button, and in mode Ask the next scan shows the pop-up for it again

#### Scenario: Restart after Offer again
- **WHEN** the owner chose Offer again for an occurrence and the manager restarts before the next scan
- **THEN** the next scan treats the occurrence as not handled

#### Scenario: Read only
- **WHEN** Read only is on and the owner clicks Offer again
- **THEN** the occurrence is listed as an invitation, Decline stays disabled and nothing is sent

### Requirement: The list shows only open invitations

After a check the page SHALL list only invitations that are still open; ones the check declined or gave up on SHALL not be listed, and the result line SHALL still count them as found. Decline on an invitation that was declined meanwhile SHALL send nothing and SHALL remove it from the list.

#### Scenario: Check now in mode Automatic
- **WHEN** the mode is Automatic and Check now declines two invitations
- **THEN** the result line counts both as found and declined, and neither is listed with a Decline button

#### Scenario: Declined meanwhile
- **WHEN** an invitation was declined by a check while it was still shown on the page and the user clicks Decline on it
- **THEN** no second decline is sent and the invitation leaves the list
