## MODIFIED Requirements

### Requirement: Only invitations of others are declined

A candidate SHALL be a meeting occurrence that starts inside a vacation period, whose organizer is someone else, that the user has not declined yet, that the organizer has not cancelled, that lies within the look-ahead (default 90 days, 7 to 366) and in the default calendar of a visible account, and that was not handled before. Own appointments, own meetings, cancelled meetings and occurrences that only end inside the period SHALL never be candidates. Occurrences of a series SHALL be declined one by one, never the whole series.

#### Scenario: Own meeting
- **WHEN** the user organizes a meeting during his vacation
- **THEN** it is not declined and not reported

#### Scenario: Series
- **WHEN** a weekly series of someone else has two occurrences in the vacation
- **THEN** exactly those two occurrences are declined and the other occurrences stay accepted

#### Scenario: Cancelled by the organizer
- **WHEN** the organizer cancelled a meeting in the vacation and Outlook still shows it as "Canceled: …"
- **THEN** it is not listed, not reported and not declined

### Requirement: Decline template

The decline text SHALL come from a template in the settings with the placeholders {organizer}, {organizer_first_name}, {organizer_last_name}, {subject}, {start}, {vacation_start}, {vacation_end}, {return_date}, {my_name}, {my_first_name}, {my_last_name} and {invitation_excerpt}. First and last names SHALL come from the Exchange address book for the organizer and for the mailbox owner; only without an address book entry SHALL they be guessed from the display name ("Muster, Max" by the comma, a mail address by its parts, else first and last word). {my_name} SHALL be first and last name and never a mail address. A default template in the owner's wording SHALL be present and editable; "Restore default" SHALL bring it back. Unknown placeholders SHALL stay as written and the page SHALL warn about them.

#### Scenario: Placeholders
- **WHEN** Max Muster invites to "Review" on 2027-07-14 10:00 and the vacation lasts 2027-07-12 to 2027-07-23
- **THEN** the text names Max, "Review", 14.07.2027 10:00, 12.07.2027 to 23.07.2027 and return 26.07.2027

#### Scenario: Display name "Last First Department"
- **WHEN** the organizer's display name is "Muster Max Abteilung" and the address book knows first name Max and last name Muster
- **THEN** {organizer_first_name} is Max and {organizer_last_name} is Muster

#### Scenario: Own name
- **WHEN** Outlook names the mailbox after its mail address and the address book knows the owner as Erika Beispiel
- **THEN** {my_name} is "Erika Beispiel", {my_first_name} is Erika and {my_last_name} is Beispiel
