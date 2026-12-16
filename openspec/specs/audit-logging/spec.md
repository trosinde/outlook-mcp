# audit-logging Specification

## Purpose

The audit log of every tool call and the technical log (owner spec sections 5 and 7). Data stays local.

## Requirements

### Requirement: Every call is audited

Every tool call SHALL be stored in the audit log with time, client, tool, parameters without mail text, result, whether an approval was needed and who gave it. The audit log SHALL be a SQLite database at %LOCALAPPDATA%\OutlookMcpData\audit.db with configurable retention (default 30 days); older entries SHALL be deleted daily.

#### Scenario: Send call
- **WHEN** outlook_mail_send is approved and executed
- **THEN** the audit entry shows client, tool, recipients count, result and the approval, but no body text

### Requirement: Technical log without mail content

The technical log SHALL be written with Serilog to %LOCALAPPDATA%\OutlookMcpData\logs\, rolling daily and keeping 14 files. It MUST NOT contain mail texts, subjects or recipients, except at log level Debug, which SHALL reset itself to Information after 24 hours.

#### Scenario: Information level
- **WHEN** tools run at log level Information
- **THEN** the log files contain no mail content, subject or recipient

#### Scenario: Debug expires
- **WHEN** Debug was switched on 24 hours ago
- **THEN** the level is back at Information

### Requirement: No Windows EventLog

The product MUST NOT write to the Windows EventLog, because creating an event source needs administrator rights.

#### Scenario: Start without admin
- **WHEN** the manager starts for the first time as a standard user
- **THEN** no event source is created and no elevation is requested

### Requirement: No telemetry

The product MUST NOT send telemetry or use cloud services.

#### Scenario: Offline machine
- **WHEN** the computer has no internet connection
- **THEN** all functions except update checks work

### Requirement: Who approved

Every audit entry SHALL say how the call was allowed: policy (level allowed), user (approved in dialog or toast), session (session exception), or that it was denied by policy, denied by the user or expired.

#### Scenario: Session exception
- **WHEN** a second send runs because the user chose "Für diese Sitzung immer erlauben"
- **THEN** its audit entry says approved by session

### Requirement: Helper actions are audited

Every action of the vacation helper SHALL be stored in the audit log with client "Vacation decline", tool outlook_calendar_decline, subject, organizer, start, mode (automatic, approved, manual, ask or offer_again), whether the text was edited, whether the default or a custom template was used, the result and the approver. Report-only findings SHALL be logged with result reported. The decline text SHALL not be stored.

#### Scenario: Automatic decline
- **WHEN** the helper declines an invitation in mode Automatic
- **THEN** the log shows client Vacation decline, the subject, mode automatic and result OK, but no decline text

### Requirement: Offer again is audited

Offer again on the vacation page SHALL be logged like a helper action with mode offer_again, result reset and approver user, without text_edited and template.

#### Scenario: Offer again
- **WHEN** the owner chooses Offer again for a rejected invitation
- **THEN** the log shows client Vacation decline, the subject, mode offer_again, result reset and approved by user

### Requirement: Saved attachments are audited without content

Every call of outlook_mail_save_attachments SHALL be audited like other calls; the audit entry SHALL list per attachment its file name, size, target path and whether text was extracted. Attachment content and extracted text MUST NOT be stored in the audit log or the technical log.

#### Scenario: PDF saved
- **WHEN** a PDF attachment is saved and its text returned
- **THEN** the audit entry names the file, size and path, and neither log contains the text
