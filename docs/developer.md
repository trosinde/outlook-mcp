# Developer guide

Architecture, build, tests, release and repository setup. Structure, stack, workflows and process follow the other MCP
servers (trosinde/AzDO-mcp, trosinde/SonarQube-mcp, trosinde/polarion-mcp). Decisions are in
[`docs/decisions/`](decisions/) (German), the specs in [`openspec/specs/`](../openspec/specs/).

## Processes

```mermaid
flowchart LR
    subgraph Clients
        CC[Claude Code]
        OC[OpenCode]
    end
    CC -- stdio --> B1[OutlookMcp.exe]
    OC -- stdio --> B2[OutlookMcp.exe]
    B1 -- "Named pipe OutlookMcp.&lt;SID&gt;" --> M
    B2 -- "Named pipe" --> M
    subgraph M[OutlookMcpManager.exe · one instance per user]
        PS[PipeServer] --> S[McpSession per connection]
        S --> TR[ToolRegistry · shared]
        TR --> AH[AdapterHost]
        AH -- loads by name --> A[OutlookMcp.Outlook.dll · COM]
        T[Tray]
        L[Serilog file log]
    end
    A -- STA thread --> O[(Classic Outlook)]
```

- **OutlookMcp.exe** (console): copies bytes between stdio and the pipe and does not read the protocol (decision
  0002). If no Manager runs, it starts `OutlookMcpManager.exe` from its own folder and waits at most 15 s
  (`ManagerConnector`). Messages go to stderr only.
- **OutlookMcpManager.exe** (WPF, no console): the mutex `Local\OutlookMcpManager.<SID>` prevents a second instance.
  `PipeServer` accepts any number of connections, each becomes its own MCP session. All sessions share one
  `ToolRegistry`; changes to it reach every client as `notifications/tools/list_changed`.
- **Pipe**: `OutlookMcp.<SID>`, ACL for the own SID only, NETWORK denied. The bridge connects with `CurrentUserOnly`
  and rejects a pipe owned by another user (decision 0003).

## First call

```mermaid
sequenceDiagram
    participant C as MCP client
    participant B as OutlookMcp.exe
    participant M as OutlookMcpManager.exe
    C->>B: starts (stdio)
    B->>M: connect pipe (500 ms)
    alt Manager not running
        B->>M: start process (--from-bridge)
        loop up to 15 s
            B->>M: connect pipe
        end
    end
    C->>B: initialize
    B->>M: bytes 1:1
    M-->>B: serverInfo "outlook", tools.listChanged
    B-->>C: bytes 1:1
```

## Projects

```mermaid
flowchart TD
    Core[OutlookMcp.Core · net10.0]
    Outlook[OutlookMcp.Outlook · COM] --> Core
    Fake[OutlookMcp.Fake · tests only] --> Core
    Manager[OutlookMcp.Manager · WPF] --> Core
    Manager -. loads at runtime .-> Outlook
    Manager -. loads at runtime, tests only .-> Fake
    Stdio[OutlookMcp.Stdio · console] --> Core
    Tests[OutlookMcp.Tests · net10.0] --> Core
    IT[OutlookMcp.IntegrationTests · Windows] --> Manager
    IT -. builds .-> Stdio
```

Inside the Manager: `Shell/` holds the main window, navigation and the window service; `Pages/` one view model and
one view per page (Overview, Accounts, MCP clients, Tools & permissions, Log, Settings); `Vacation/` the vacation page;
`Tray/` icon and menu; `Approvals/` dialog, pop-up and toast; `Hosting/` pipe server, adapter, health check, update.
Texts come from `Resources/Strings.resx`, in XAML via `{res:Text Key}`. Logic that needs no WPF lives in Core and is
tested there: `Clients/` (client configuration with backup), `Audit/AuditQuery` (log filter, figures, CSV).

Manager and Core do not reference the adapter. `AdapterHost` loads `OutlookMcp.<Name>.dll` from its own folder, finds
the `IOutlookAdapterFactory` and publishes only the tools whose capability the adapter reports (decision 0009).

## Gate for every call

```mermaid
flowchart LR
    C[tools/call] --> G[GatedTool → ToolGate]
    G --> P{Level}
    P -- blocked --> D1[DENIED_BY_POLICY]
    P -- ask --> A[Dialog + toast]
    A -- rejected / 120 s --> D2[DENIED_BY_USER]
    A -- approved --> X[Tool → store]
    P -- allowed / session --> X
    X --> R[Result]
    D1 --> L[(audit.db)]
    D2 --> L
    R --> L
```

Blocked tools and (with Read only) changing tools are not listed in `tools/list`. Every settings change republishes
the list and clients get `list_changed` (decision 0013).

## Outlook connection (COM)

```mermaid
sequenceDiagram
    participant T as Tool (Core)
    participant C as OutlookConnection
    participant S as STA thread
    participant O as Outlook
    T->>C: RunAsync(work)
    C->>S: Dispatcher.InvokeAsync
    S->>S: OUTLOOK running? else OUTLOOK_NOT_RUNNING / NEW_OUTLOOK_UNSUPPORTED
    S->>O: Table / Restrict / GetItemFromID
    loop every 250 ms until answer
        C->>C: security prompt visible? → SECURITY_PROMPT
        C->>C: > 30 s? → OUTLOOK_BUSY
    end
    O-->>S: data
    S-->>T: neutral models (no COM types)
```

Connection lost → reconnect once; if Outlook is gone, `OUTLOOK_NOT_RUNNING`, otherwise work continues without a
restart (decision 0010).

## Locations

| What | Where |
|---|---|
| Program (Velopack) | `%LOCALAPPDATA%\OutlookMcp\` – deleted on uninstall |
| Settings | `%APPDATA%\OutlookMcp\settings.json` (decision 0016) |
| Audit log | `%LOCALAPPDATA%\OutlookMcpData\audit.db` (decisions 0015, 0020) |
| Technical log | `%LOCALAPPDATA%\OutlookMcpData\logs\manager-YYYYMMDD.log`, 14 files |
| Toast registration | `HKCU\Software\Classes\AppUserModelId\<path>`, `HKCU\Software\Classes\CLSID\{…}` |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `OutlookMcpManager` |

With `OUTLOOKMCP_INSTANCE=<name>` pipe, mutex and folders get the suffix `-<name>` (tests only).

## Build and test

.NET SDK as in `global.json`. On Windows everything builds; on Linux/WSL the solution builds with
`EnableWindowsTargeting` and only the Core tests run (R11).

```
dotnet build OutlookMcp.slnx
dotnet test --solution OutlookMcp.slnx --filter-not-trait "Category=Outlook"   # unit and process tests
dotnet test --project tests/OutlookMcp.Tests                                    # Core only (Linux/WSL)
pwsh build/coverage-gate.ps1 -Results TestResults                              # Core line coverage >= 80 %
npx @fission-ai/openspec@1.17.0 validate --all --strict
python3 build/check-licenses.py OutlookMcp.slnx                                 # no GPL/AGPL
```

Tests with a real Outlook (`--filter-trait "Category=Outlook"`) run only locally, see `CLAUDE.md`.

## CI

`.github/workflows/ci.yml` on every pull request and push to `main`:

| Job | Runner | Required by the ruleset |
|---|---|---|
| `Build and test (Windows)` | windows-latest | yes |
| `OpenSpec validate` | ubuntu-latest | yes |
| `Core tests (Linux) and licences` | ubuntu-latest | no |

`signing-test.yml` runs when the release scripts change: a signed build with a throwaway certificate must pass the
signature check; a patched, an unsigned and a foreign-signed binary must fail it.

## Release

A tag `vX.Y.Z` starts `.github/workflows/release.yml`, which calls `build/Build-Release.ps1`:

1. restore, build, test (Release, without `Category=Outlook`)
2. publish `OutlookMcpManager.exe`, `OutlookMcp.exe` and `OutlookMcp.Outlook.dll` self-contained (win-x64)
3. build the manual (`build/Build-Manual.ps1`: `docs/manual/*.md` → HTML → PDF with headless Edge)
4. sign the own binaries with signtool (certificate from the secrets `SIGNING_PFX_BASE64` / `SIGNING_PFX_PASSWORD`)
5. portable zip (no `Update.exe`), Velopack setup `OutlookMcp-win-Setup.exe` (per user, Start menu entry)
6. verify all signatures (`build/Test-ReleaseSignatures.ps1`), write `SHA256SUMS.txt`, create the GitHub release

Regular releases must be signed; tags with `-` (`v2.0.0-rc.1`) are prereleases and may be unsigned. Locally:

```
pwsh build/Build-Release.ps1 -Version 2.0.0-rc.1
```

## Repository setup

`build/Setup-Repository.ps1` (PowerShell 7 and `gh`, logged in as the owner) brings the GitHub repository into the same
state as the other MCP servers and checks it:

- squash merge only, delete branch after merge, no wiki/projects/discussions
- Dependabot security updates, secret scanning with push protection, private vulnerability reporting
- Actions: default token read only, workflows cannot approve pull requests, first-time contributors need approval
- ruleset **main protection**: pull request required, no deletion or force push, checks `Build and test (Windows)` and
  `OpenSpec validate` must be green
- self-signed code signing certificate `CN=Outlook MCP Manager` (RSA 3072, 3 years) as Actions secrets; the public
  part goes to `build/signing/OutlookMcp.cer`

```
pwsh build/Setup-Repository.ps1 -WhatIf     # show what would change
pwsh build/Setup-Repository.ps1             # apply and audit
pwsh build/Test-RepositorySetup.ps1         # audit only
```

After the first run commit `build/signing/OutlookMcp.cer` and put its thumbprint into `SECURITY.md`. The Claude Code
command `/setup-repository` does all of this step by step in a local session with the owner's `gh` login.

## Screenshots for the manual

`tools/Screenshots` (not in the solution, Windows only) renders the real Manager views with placeholder data from the
fake adapter to `docs/manual/images/*.png`: every page of the main window (`page-*.png`, `vacation-page.png`), the
pop-up of the vacation helper, the approval dialog and the tray menu, plus the README pictures in `docs/assets`. The workflow `screenshots.yml` runs it on every pull request that changes the Manager and uploads the images as
artifact `screenshots`; commit them when the UI changed. Locally: `dotnet run -c Release --project tools/Screenshots -- .`
