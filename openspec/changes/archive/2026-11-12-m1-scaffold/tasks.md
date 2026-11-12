# Tasks: m1-scaffold

## 1. Repository and build

- [x] 1.1 `global.json` (SDK 10.0.403, Microsoft Testing Platform), `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore`, `.gitattributes`; verify: `dotnet build OutlookMcp.slnx` has 0 warnings
- [x] 1.2 Solution with six projects; verify: build on Windows and under WSL succeeds

## 2. Core

- [x] 2.1 Names (`ProductInfo`, `UserScope`, `InstanceName`), `AppPaths`, `ErrorCodes` with tests first; verify: `NamesTests`, `AppPathsTests`
- [x] 2.2 `ManagerConnector` (start manager, wait max. 15 s) with tests first; verify: `ManagerConnectorTests`
- [x] 2.3 `StreamRelay` (bytes 1:1, ends when a side closes) with tests first; verify: `StreamRelayTests`
- [x] 2.4 `McpSession` and `ToolRegistry` (server "outlook", listChanged, shared tools) with tests first; verify: `McpSessionTests` over in-memory pipes
- [x] 2.5 `AutostartManager` (on / off / other folder) with tests first; verify: `AutostartManagerTests`

## 3. Bridge and manager

- [x] 3.1 `OutlookMcp.exe`: pipe connector with `CurrentUserOnly`, manager starter, relay, messages on stderr only; verify: process tests
- [x] 3.2 `OutlookMcpManager.exe`: mutex, host, pipe server with ACL, Serilog (14 files, MCP SDK at warning); verify: `Second_manager_start_exits_and_keeps_the_first`, log check
- [x] 3.3 Tray with status line, «Mit Windows starten», «Beenden»; texts DE/EN from resources; icons; verify: manual check in the PR
- [x] 3.4 `RegistryAutostartStore` on HKCU; verify: `RegistryAutostartTests` against a throw-away key

## 4. Integration

- [x] 4.1 Process tests: initialize and tools/list through the bridge, two clients, stdin close, unknown method, second manager; verify: green three runs in a row
- [x] 4.2 Self-contained publish smoke test without installed .NET; verify: initialize answered, bridge exit code 0

## 5. Pipeline and docs

- [x] 5.1 `.github/workflows/build.yml` (Windows: OpenSpec, build, test, coverage, publish, ZIP; Linux: R11); verify: green run on the PR
- [x] 5.2 OpenSpec init, baseline specs, this change; verify: `openspec validate --all --strict`
- [x] 5.3 `CLAUDE.md`, `README.md`, `CHANGELOG.md`, `docs/architecture.md`, decisions 0001–0007; verify: review in the PR

## Workflow follow-up

- Owner reviews and merges the pull request.
- After the merge: `openspec archive m1-scaffold`.
