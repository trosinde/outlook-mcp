# Tasks: m2-read-tools

## 1. Core contracts

- [x] 1.1 Models, store interfaces, `IOutlookAdapter`, `OutlookException`, new codes `INVALID_ARGUMENT`, `OUTLOOK_BUSY`; verify: unit tests
- [x] 1.2 Date input/output with time zone, limits, HTML → Markdown, visibility default; tests first; verify: unit tests
- [x] 1.3 Free-slot search; tests first; verify: unit tests
- [x] 1.4 Contract test suite (abstract) and fake adapter passing it; verify: contract tests for fake

## 2. Tools

- [x] 2.1 Eight reading tools with error results and capability filter; tests first against the fake; verify: tool tests
- [x] 2.2 `docs/tools.md`; verify: review

## 3. Adapter loading

- [x] 3.1 `AdapterLoader` in the manager with fixed name list; tools registered at start; verify: process tests with `OUTLOOKMCP_ADAPTER=fake`

## 4. COM adapter

- [x] 4.1 STA dispatcher with watchdog and security-prompt detection; verify: unit test of dispatcher, local check
- [x] 4.2 Connection (process check, attach, reconnect); verify: local tests
- [ ] 4.3 Mail, categories, calendar, availability; verify: contract tests on temporary PST (category Outlook), performance check — NOT verified against real Outlook: on the owner\'s machine Outlook refuses programmatic writes, so the COM contract is skipped (ADR 0012); the three read-only mailbox tests pass

## 5. Pipeline and docs

- [x] 5.1 Publish adapter into ZIP, coverage gate 80 % for Core; verify: green CI
- [x] 5.2 Decisions 0008–0012, architecture, CHANGELOG; verify: review

## Workflow follow-up

- Owner reviews and merges the pull request; then `openspec archive m2-read-tools`.
