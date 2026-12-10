## ADDED Requirements

### Requirement: Default sender

settings.json SHALL have default_account, set on the Accounts page. A tool called without account SHALL use this account when it is visible, otherwise the Outlook default account.

#### Scenario: Own default
- **WHEN** default_account names a visible Exchange account and outlook_mail_send is called without account
- **THEN** the mail is sent from that account
