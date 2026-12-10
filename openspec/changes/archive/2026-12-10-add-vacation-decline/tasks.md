## 0. Approval

- [x] 0.1 Owner approved the change on 2026-12-10, incl. mode Off by default, decline only what starts in the vacation, weekend-separated periods merged, German default template. Implementation starts after `align-with-mcp-family` is merged and archived.

## 1. Core (tests first)

- [x] 1.1 `VacationRule` matcher (category, tag, all-day, out of office) with tests
- [x] 1.2 Period builder: own entries only, merge overlaps and weekends, tests incl. series and time zones
- [x] 1.3 Candidate finder (D3) with tests against the fake adapter
- [x] 1.4 Template renderer with all placeholders, unknown placeholders kept, tests
- [x] 1.5 Mode logic incl. Read only → Report only, de-duplication store interface, tests
- [x] 1.6 Health evaluation (`AdapterStatus` states → tray colour and text), tests

## 2. Adapters

- [x] 2.1 Fake adapter: vacation entries, invitations, decline with text, status states
- [x] 2.2 COM adapter: extended `GetStatusAsync` (installed, running, new Outlook, prompt, profile)
- [x] 2.3 Contract tests for decline with message and status states

## 3. Manager

- [x] 3.1 `VacationDeclineService` (scheduler, no parallel scans, pauses while Outlook unreachable)
- [x] 3.2 Approval window variant with editable decline text; toast with Approve/Reject/Edit
- [x] 3.3 Health polling every 30 s; tray icon red/yellow/green and status line
- [x] 3.4 Tray: helper status line, switch on/off, "Recent declines" (opens the page with the last declines until the M4 log page exists)
- [x] 3.5 `vacation_handled` table in `audit.db`, cleaned with the retention

## 4. Settings, log, UI

- [x] 4.1 `settings.json` section `vacation_decline` with schema migration
- [x] 4.2 Audit entries (D9); log filter "Vacation decline"
- [x] 4.3 Page "Vacation decline" (artboard 11) – own window from the tray until the milestone 4 window exists (decision 0021, Nachtrag)

## 5. Docs and close

- [x] 5.1 Manual chapter "Vacation decline"; tray and troubleshooting updated
- [ ] 5.2 `openspec validate --all --strict`; after the merge `openspec archive add-vacation-decline`
