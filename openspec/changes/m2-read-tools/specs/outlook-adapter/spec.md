## ADDED Requirements

### Requirement: Adapter loaded by name at runtime

The manager SHALL load the adapter assembly OutlookMcp.<Name>.dll from its own folder at start-up, choosing from a fixed list of known names (com, fake). The default SHALL be com; the environment variable OUTLOOKMCP_ADAPTER MAY select another known name. Unknown names MUST be rejected and no other assembly SHALL be loaded.

#### Scenario: Fake adapter in tests
- **WHEN** the manager starts with OUTLOOKMCP_ADAPTER=fake
- **THEN** the fake adapter serves all tools and no COM call is made

#### Scenario: Unknown adapter
- **WHEN** OUTLOOKMCP_ADAPTER names an unknown adapter
- **THEN** the manager logs an error and falls back to com

### Requirement: Outlook is never started by the server

The COM adapter MUST NOT start Outlook. It SHALL attach only to a running classic Outlook and otherwise report OUTLOOK_NOT_RUNNING, or NEW_OUTLOOK_UNSUPPORTED when only the new Outlook runs or classic Outlook is not installed.

#### Scenario: Outlook closed
- **WHEN** a tool is called while Outlook is closed
- **THEN** the call fails with OUTLOOK_NOT_RUNNING and no Outlook process is started

### Requirement: Busy Outlook and security prompts

Every COM call SHALL be watched. If Outlook shows a security dialog during the call, the call SHALL fail with SECURITY_PROMPT; if Outlook does not answer within 30 seconds, it SHALL fail with OUTLOOK_BUSY.

#### Scenario: Security dialog
- **WHEN** Outlook shows its security dialog while a tool reads addresses
- **THEN** the tool fails with SECURITY_PROMPT instead of waiting

### Requirement: Fake adapter

An in-memory fake adapter SHALL implement all store interfaces and SHALL pass the shared contract tests. It SHALL be used for unit and CI process tests and SHALL NOT be shipped.

#### Scenario: CI without Outlook
- **WHEN** the pipeline runs on a machine without Outlook
- **THEN** all reading tools are exercised through bridge and manager with the fake adapter
