## MODIFIED Requirements

### Requirement: Editable decline text on approval

In mode Ask the pop-up SHALL show the invitation (organizer, subject, start, vacation period) and the rendered decline text in an editable field. Approve SHALL send the text as shown, Reject SHALL mark the occurrence as handled without sending, and a timeout SHALL leave it for a later scan with at most one pop-up per occurrence and day. A rejected occurrence SHALL not be offered again unless the owner chooses Offer again for it.

#### Scenario: Edited text
- **WHEN** the user changes the text in the pop-up and clicks Approve
- **THEN** the decline response contains the changed text and the audit entry has text_edited true

#### Scenario: Reject
- **WHEN** the user clicks Reject
- **THEN** nothing is sent and the occurrence is not offered again

## ADDED Requirements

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
