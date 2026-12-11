## MODIFIED Requirements

### Requirement: Helper actions are audited

Every action of the vacation helper SHALL be stored in the audit log with client "Vacation decline", tool outlook_calendar_decline, subject, organizer, start, mode (automatic, approved, manual, ask or offer_again), whether the text was edited, whether the default or a custom template was used, the result and the approver. Report-only findings SHALL be logged with result reported. Offer again SHALL be logged with mode offer_again, result reset and approver user, without text_edited and template. The decline text SHALL not be stored.

#### Scenario: Automatic decline
- **WHEN** the helper declines an invitation in mode Automatic
- **THEN** the log shows client Vacation decline, the subject, mode automatic and result OK, but no decline text

#### Scenario: Offer again
- **WHEN** the owner chooses Offer again for a rejected invitation
- **THEN** the log shows client Vacation decline, the subject, mode offer_again, result reset and approved by user
