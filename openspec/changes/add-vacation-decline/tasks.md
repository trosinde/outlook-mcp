## 0. Approval

- [x] 0.1 Owner approved the change on 2026-12-10, incl. mode Off by default, decline only what starts in the vacation, weekend-separated periods merged, German default template. Implementation starts after `align-with-mcp-family` is merged and archived.

## 1. Core (tests first)

- [ ] 1.1 `VacationRule` matcher (category, tag, all-day, out of office) with tests
- [ ] 1.2 Period builder: own entries only, merge overlaps and weekends, tests incl. series and time zones
- [ ] 1.3 Candidate finder (D3) with tests against the fake adapter
- [ ] 1.4 Template renderer with all placeholders, unknown placeholders kept, tests
- [ ] 1.5 Mode logic incl. Read only → Report only, de-duplication store interface, tests
- [ ] 1.6 Health evaluation (`AdapterStatus` states → tray colour and text), tests

## 2. Adapters

- [ ] 2.1 Fake adapter: vacation entries, invitations, decline with text, status states
- [ ] 2.2 COM adapter: extended `GetStatusAsync` (installed, running, new Outlook, prompt, profile)
- [ ] 2.3 Contract tests for decline with message and status states

## 3. Manager

- [ ] 3.1 `VacationDeclineService` (scheduler, no parallel scans, pauses while Outlook unreachable)
- [ ] 3.2 Approval window variant with editable decline text; toast with Approve/Reject/Edit
- [ ] 3.3 Health polling every 30 s; tray icon red/yellow/green and status line
- [ ] 3.4 Tray: helper status line, switch on/off, "Recent declines"
- [ ] 3.5 `vacation_handled` table in `audit.db`, cleaned with the retention

## 4. Settings, log, UI

- [ ] 4.1 `settings.json` section `vacation_decline` with schema migration
- [ ] 4.2 Audit entries (D9); log filter "Vacation decline"
- [ ] 4.3 Page "Vacation decline" (artboard 11) – with milestone 4 window, or as first page of it

## 5. Docs and close

- [ ] 5.1 Manual chapter "Vacation decline"; tray and troubleshooting updated
- [ ] 5.2 `openspec validate --all --strict`; after the merge `openspec archive add-vacation-decline`
