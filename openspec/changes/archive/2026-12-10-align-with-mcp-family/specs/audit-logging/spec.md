## MODIFIED Requirements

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
