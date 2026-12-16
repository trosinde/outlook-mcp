# Spec Delta

## ADDED Requirements

### Requirement: Saved attachments are audited without content

Every call of outlook_mail_save_attachments SHALL be audited like other calls; the audit entry SHALL list per attachment its file name, size, target path and whether text was extracted. Attachment content and extracted text MUST NOT be stored in the audit log or the technical log.

#### Scenario: PDF saved
- **WHEN** a PDF attachment is saved and its text returned
- **THEN** the audit entry names the file, size and path, and neither log contains the text
