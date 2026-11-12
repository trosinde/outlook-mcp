# outlook-adapter Specification

## Purpose

The Outlook connection is an exchangeable strategy. Core defines neutral interfaces; adapters implement them. Version 1 ships the COM adapter for classic Outlook (owner spec sections 3 and 10).

## Requirements

### Requirement: Neutral store interfaces in Core

IMailStore, ICalendarStore and ICategoryStore SHALL live in OutlookMcp.Core and SHALL use only own models: no COM types, no EntryID and no Outlook enums. Tools, permissions, approvals, audit and UI SHALL depend only on these interfaces.

#### Scenario: Core without COM
- **WHEN** OutlookMcp.Core is built
- **THEN** it references no COM interop and no Windows-only API

### Requirement: Adapters in their own projects

Each adapter SHALL live in its own project (OutlookMcp.Outlook for COM; later for example OutlookMcp.OutlookWeb). Core and the manager MUST NOT reference an adapter's types directly; the adapter SHALL be chosen at start-up by dependency injection from the settings. In version 1 only COM exists and the choice SHALL be hidden in the UI.

#### Scenario: Adapter choice
- **WHEN** the manager starts with the default settings
- **THEN** the COM adapter is active and no adapter choice is shown

### Requirement: Adapter self-description

An adapter SHALL report through IOutlookAdapter its name, its state (ready, not signed in, unreachable) and its capabilities. Tools the active adapter cannot perform SHALL NOT be offered to clients.

#### Scenario: Missing capability
- **WHEN** the active adapter does not support a tool
- **THEN** that tool is absent from tools/list

### Requirement: Opaque element ids

Every element SHALL carry an id that is an opaque string chosen by the adapter (COM: built from EntryID and StoreID). Tools and clients MUST NOT interpret it.

#### Scenario: Follow-up call
- **WHEN** a client passes an id from outlook_mail_list to outlook_mail_get
- **THEN** the same element is returned

### Requirement: Shared contract tests

One set of contract tests SHALL check every adapter the same way: the fake adapter, the COM adapter and future adapters. An adapter SHALL count as done only when it passes them.

#### Scenario: New adapter
- **WHEN** a new adapter is added
- **THEN** it runs the shared contract tests and must pass them

### Requirement: COM on a dedicated STA thread

The COM adapter SHALL run all COM calls on one dedicated STA thread with a message pump, never on thread-pool threads. It SHALL connect with new Outlook.Application() (attaching to the running instance), SHALL release COM objects consistently and SHALL read only the needed fields using Restrict/Find instead of reading large folders completely. Interop SHALL come from a NuGet package or late binding, never from GAC paths.

#### Scenario: Large mailbox
- **WHEN** outlook_mail_list asks for 50 items in a mailbox with 50,000 mails
- **THEN** the answer arrives in under 3 seconds

### Requirement: Clear Outlook availability errors

If Outlook is not open, closed during operation or the "new Outlook" is active, the client SHALL get a clear error code (OUTLOOK_NOT_RUNNING or NEW_OUTLOOK_UNSUPPORTED) and the tray SHALL show a hint. When Outlook is available again, work SHALL continue without restarting the manager. Outlook security prompts (Object Model Guard) SHALL be detected and reported as SECURITY_PROMPT, not as a timeout.

#### Scenario: Outlook closed and reopened
- **WHEN** Outlook is closed, a tool is called, Outlook is opened again and the tool is called again
- **THEN** the first call fails with OUTLOOK_NOT_RUNNING and the second succeeds without restart

#### Scenario: New Outlook active
- **WHEN** only the new Outlook is running
- **THEN** calls fail with NEW_OUTLOOK_UNSUPPORTED and the window shows a hint
