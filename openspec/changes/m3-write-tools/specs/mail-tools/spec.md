## ADDED Requirements

### Requirement: Markdown without raw HTML

Markdown bodies SHALL be converted to HTML with raw HTML in the input disabled, so text from the model cannot hide content or add scripts.

#### Scenario: HTML in the input
- **WHEN** a draft body contains `<span style="display:none">secret</span>`
- **THEN** the stored HTML shows the text literally instead of hiding it

### Requirement: Follow-up flags

outlook_mail_set_followup SHALL accept today, tomorrow, this_week, next_week, no_date or a due date, and outlook_mail_clear_followup SHALL remove the flag.

#### Scenario: Flag for tomorrow
- **WHEN** set_followup is called with tomorrow
- **THEN** Outlook shows the mail flagged with tomorrow's due date
