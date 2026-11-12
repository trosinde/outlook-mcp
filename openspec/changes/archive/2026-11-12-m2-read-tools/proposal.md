# Proposal: m2-read-tools (Milestone 2 – Core und Lese-Tools)

## Why

Milestone 1 delivered an empty server. Milestone 2 connects it to Outlook behind the exchangeable adapter of spec section 3 and offers the eight reading tools, so the owner's category use case (show categories, pick one, fetch the newest five mails) works up to the drafting step.

## What Changes

- Core: store interfaces `IMailStore`, `ICalendarStore`, `ICategoryStore`, `IOutlookAdapter` with own models and opaque ids; `OutlookException` with the neutral codes.
- Core: the eight reading tools, shared rules (ISO 8601 with time zone, HTML read as Markdown, limit 50/500 with `has_more`, fixed error codes), free-slot search for `suggest_alternative`, default visibility (shared mailboxes of other people hidden).
- Shared contract tests that every adapter must pass.
- New project `OutlookMcp.Fake`: in-memory adapter, loadable like the COM adapter (owner approval of 2026-11-12). Not shipped.
- `OutlookMcp.Outlook`: COM adapter with late binding on a dedicated STA dispatcher; Table queries with Restrict; clear errors for closed, new and busy Outlook and for security prompts; reconnect without restart.
- Manager loads the adapter at runtime by name (`com`, `fake`) from its own folder; tools the adapter cannot do are not offered.
- Package: ReverseMarkdown 6.3.0.
- CI: adapter in the ZIP, process tests with the fake adapter through bridge and manager, 80 % line coverage gate for Core.
- `docs/tools.md` with all parameters and answers of the reading tools.

## Out of Scope

- All changing, sending and deleting tools, Markdown → HTML, permissions, approvals, audit, settings.json (milestone 3).
- Account visibility switches and adapter choice in the UI (milestone 4); in this milestone visibility uses the spec default and the adapter is `com` unless `OUTLOOKMCP_ADAPTER` says otherwise.

## Acceptance criteria (spec section 9) this change contributes to

- «Outlook geschlossen → klarer Fehler. Outlook wieder offen → es geht ohne Neustart weiter»
- «"Neues Outlook" aktiv → Fehler NEW_OUTLOOK_UNSUPPORTED» (the window hint follows in milestone 4)
- «outlook_mail_list mit 50 Treffern in einem Postfach mit 50 000 Mails in unter 3 s»
- «outlook_mail_list_categories liefert alle Kategorien der Hauptliste mit Farbe, auch solche, die nur an Mails hängen»
- «outlook_mail_list mit category, folder=inbox, limit=5 liefert die neuesten 5 Mails dieser Kategorie»
- «Claude Code findet … alle erlaubten Tools und ruft sie erfolgreich auf» (reading tools)
- «Kein Mailinhalt im technischen Log bei Log-Level Information»

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `outlook-adapter`: runtime loading by name, late binding, no automatic Outlook start, busy and security-prompt handling, fake adapter.
- `mail-tools`: tool errors as tool results; folder selection; body length limit.
- `calendar-tools`: free-slot search rules; recurring occurrences.
- `deployment`: coverage gate.

## Impact

- New project `OutlookMcp.Fake` (deviation from the project table of spec section 3, approved by the owner).
- Reads the user's Outlook; writes nothing. Local integration tests create a temporary PST, use it and remove it again.
