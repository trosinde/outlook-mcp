# Outlook MCP Manager

MCP server for classic Outlook in .NET 10 plus a WPF tray app (Outlook MCP Manager) that manages permissions,
approvals and the audit log. Template for structure, stack, workflows, release and repository setup: trosinde/AzDO-mcp,
trosinde/SonarQube-mcp, trosinde/polarion-mcp (OpenSpec change `align-with-mcp-family`).

## Source of truth
- Specification: https://claude.ai/artifact/ScMNFcYpcK3xncHtR9NWV9
- UI template (8 screens): https://claude.ai/artifact/8196XXjEWe5UGdDEyyFxtT – copy, mapping to WPF views and
  completeness check in `docs/ui-proposal/` (as in the other MCP servers).
- `openspec/specs/` is the transferred baseline; changes to the links come in as a change.
- Owner decisions that deviate from the links are in `docs/decisions/` (e.g. 0018 English only, 0019 signed releases).
- No old code as template. Section 2 of the specification is mandatory; deviations only after asking.

## Hard rules
- No admin rights, no UAC. Only HKCU and the user profile; no API that needs admin rights.
- Settings in `%APPDATA%\OutlookMcp\`, audit log and logs in `%LOCALAPPDATA%\OutlookMcpData\` – never in the program
  folder (`%LOCALAPPDATA%\OutlookMcp\` is the Velopack install root and is deleted on uninstall).
- Never log mail content, subjects or recipients (exception: debug, spec section 7). The MCP SDK logs from Warning only.
- Never test sending or writing against the owner's real mailbox without his explicit consent and an address he names.
- No real mail content, addresses, names or customer data in code, tests, docs or commits; placeholders such as
  `max.muster@example.com`, "Max Muster".
- New packages only with a reason in the PR, versions only in `Directory.Packages.props`. No GPL/AGPL dependency
  (`build/check-licenses.py`).
- stdout of `OutlookMcp.exe` belongs to the MCP transport – diagnostics only to stderr.
- If a rule here conflicts with a spec under `openspec/`: stop and ask.

## Way of working
- Every change starts as an OpenSpec change under `openspec/changes/<name>/` (proposal, design, tasks, spec deltas).
- Code only after the owner approved the change. Then feature branch, pull request, stop.
- Before every PR: `openspec validate --all --strict`. `openspec archive <change>` is the last commit of the same PR,
  once CI is green; owner tasks that are still open stay unticked and are named in the PR.
- Everything in Core: test first, then the implementation.
- Decide open points of the specification and record them in `docs/decisions/NNNN-<title>.md`.
- No secrets, no `bin/`, `obj/`, `publish/`, `artifacts/` in the repository.
- PRs: git push via the alias `github-outlook-mcp`, PR and CI logs with `gh` (logged in as trosinde in WSL).
- `main` is protected (ruleset "main protection"): PR required, checks `Build and test (Windows)` and
  `OpenSpec validate` must be green, squash merge only.

## Build and test
Windows SDK (also builds WPF and COM):
```
powershell.exe -NoProfile -Command "& \"$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe\" build OutlookMcp.slnx"
powershell.exe -NoProfile -Command "& \"$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe\" test --solution OutlookMcp.slnx"
```
WSL only for Core (R11): `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 ~/.dotnet/dotnet test --project tests/OutlookMcp.Tests`.
**Do not mix both toolchains in the same clone** – they overwrite each other's `obj/`. Rebuild under Windows after a
WSL build.

Tests: xUnit v3 on Microsoft Testing Platform. Category `Process` runs in CI, `Outlook` (real Outlook) only locally:
`--filter-not-trait "Category=Outlook"`.
Outlook tests (`--filter-trait "Category=Outlook"`) only with classic Outlook running and only after a successful
build. They create a temporary PST and the category "MCP Test Rot" and remove both again; check afterwards that nothing
is left (decision 0012). If Outlook asks for access, the owner must click "Allow" – tell him before.
Adapter: `OUTLOOKMCP_ADAPTER=fake` (tests, demo) or `com` (default).
Approvals in process tests: `OUTLOOKMCP_TEST_APPROVAL=deny|timeout` (only with `OUTLOOKMCP_INSTANCE`, can never
approve). The dialog tests (`ApprovalDialogTests`) drive the real dialog by UI Automation; a toast appears briefly.
The toast registers the EXE under HKCU (`Software\Classes\AppUserModelId`, `CLSID`); the tests remove their entries
again (decision 0014).
Test instances set `OUTLOOKMCP_INSTANCE` so a running real Manager is never touched.
Coverage locally: `pwsh build/coverage-gate.ps1 -Results TestResults`.
Specs: `npx @fission-ai/openspec@1.17.0 validate --all --strict`. Licences: `python3 build/check-licenses.py OutlookMcp.slnx`.

## CI and release
- `.github/workflows/ci.yml` on PR and push to `main`: `Build and test (Windows)` (build, tests, coverage gate,
  manual HTML), `OpenSpec validate`, `Core tests (Linux) and licences` (R11).
- `.github/workflows/release.yml`: tag `vX.Y.Z` → `build/Build-Release.ps1`: tests, self-contained publish, signature,
  Velopack setup, portable zip, manual PDF, `SHA256SUMS.txt`, GitHub release. Tags with `-` (e.g. `v2.0.0-rc.1`) are
  prereleases and may be unsigned; regular releases must be signed. Tags only after asking the owner.
- `.github/workflows/signing-test.yml`: signed build with a throwaway certificate and tamper check, when release
  scripts change.
- Local release build: `pwsh build/Build-Release.ps1 -Version 2.0.0-rc.1` → `artifacts/release/`.
- Repository settings, ruleset and signing secrets: `pwsh build/Setup-Repository.ps1` (audit:
  `build/Test-RepositorySetup.ps1`), or the command `/setup-repository` – local sessions with the owner's `gh` only;
  cloud sessions cannot set rulesets or secrets.
- Dependabot only for GitHub Actions; NuGet updates by hand (decision 0006).
- CI status: `gh pr checks <nr> --repo trosinde/outlook-mcp`, failures: `gh run view <id> --log-failed`.

## Layout
| Path | What |
|---|---|
| `src/OutlookMcp.Core` | net10.0, no Windows or COM dependency: names, paths, error codes, MCP session, bridge logic, autostart logic, store interfaces, tools, permissions, audit |
| `src/OutlookMcp.Outlook` | COM adapter: late binding, STA dispatcher, watchdog |
| `src/OutlookMcp.Fake` | In-memory fake adapter, tests only, never shipped |
| `src/OutlookMcp.Manager` | `OutlookMcpManager.exe`: WPF tray, pipe server, host, Velopack hooks |
| `src/OutlookMcp.Stdio` | `OutlookMcp.exe`: stdio ↔ pipe |
| `tests/OutlookMcp.Tests` | Unit tests for Core |
| `tests/OutlookMcp.IntegrationTests` | Process, registry and Outlook tests, Windows only |
| `tests/Contracts` | Contract tests for every adapter, included in both test projects |
| `build/` | `Build-Release.ps1`, `Build-Manual.ps1` + `ManualBuilder`, `Test-ReleaseSignatures.ps1`, `Setup-Repository.ps1`, `coverage-gate.ps1`, licence check |
| `docs/manual/` | User manual (English), shipped as PDF |
| `docs/developer.md` | Architecture, build, tests, release, repository setup |
| `docs/decisions/` | Decisions (German) |

Both EXEs land in `artifacts/app/<Configuration>/`, like the shipped folder.

## Language
Everything in English: UI, server messages, manual, README, code, comments, OpenSpec, commits and PRs (decision 0018).
Decisions in `docs/decisions/` stay German.
