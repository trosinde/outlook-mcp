## ADDED Requirements

### Requirement: Outlook health check

The adapter SHALL report one of the states Ready, NotInstalled, NotRunning, NewOutlookOnly, NoProfile and SecurityPrompt by read-only checks (registry read of the Outlook class, process list, watchdog), without starting Outlook and without administrator rights. The manager SHALL check at start and every 30 seconds.

#### Scenario: Only new Outlook
- **WHEN** olk.exe runs and OUTLOOK.EXE does not
- **THEN** the state is NewOutlookOnly within 30 seconds

#### Scenario: Not installed
- **WHEN** no classic Outlook is registered
- **THEN** the state is NotInstalled and calls fail with NEW_OUTLOOK_UNSUPPORTED
