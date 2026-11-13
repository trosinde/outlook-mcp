# Tasks: m3-write-tools

## 1. Core: settings, policy, gate

- [x] 1.1 settings.json model, migration, atomic save; tests first; verify: unit tests incl. interrupted write
- [x] 1.2 Policy: groups, overrides, read-only, session exceptions, update-with-attendees; tests first; verify: unit tests
- [x] 1.3 ToolGate with approval interface and audit interface; tools/list filtered, list_changed on change; tests first; verify: tests with fake approval
- [x] 1.4 Markdown → HTML with raw HTML disabled; tests first; verify: unit tests

## 2. Tools and stores

- [x] 2.1 Write store interfaces and fake implementation; contract tests for writes; verify: fake contract green
- [x] 2.2 The 16 tools with parameters in docs/tools.md; verify: tool tests through MCP client
- [ ] 2.3 COM write operations; verify: COM contract (skipped while Outlook refuses writes), manual send test only with owner's consent — implemented; NOT verified against real Outlook (Outlook refuses programmatic writes on the owner's machine). Carried over to m4 smoke test.

## 3. Manager

- [x] 3.1 Audit store in SQLite with retention cleanup; verify: integration test
- [x] 3.2 Approval dialog after template screen 8 (DE/EN), countdown, session checkbox; verify: process test with automated answer, manual check
- [ ] 3.3 Toast with Freigeben/Ablehnen; verify: manual check — implemented; manual check pending, carried over to m4 smoke test.
- [x] 3.4 Tray: yellow icon while pending, «Nur lesen», «Offene Freigaben (n)»; verify: view-model tests, manual check
- [x] 3.5 Log level Debug resets after 24 h; verify: unit test

## 4. Docs and pipeline

- [x] 4.1 Decisions 0013–0017, architecture, CHANGELOG, tools.md; verify: review
- [x] 4.2 Green CI, coverage gate; verify: PR checks (run 43316896646: 229 passed, 0 skipped, Core 91.5 %)

## Workflow follow-up

- Owner reviews and merges; then `openspec archive m3-write-tools`.
