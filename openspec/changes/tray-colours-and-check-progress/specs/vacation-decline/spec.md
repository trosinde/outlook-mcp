## ADDED Requirements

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
