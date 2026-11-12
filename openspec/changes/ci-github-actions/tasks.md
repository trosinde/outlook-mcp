# Tasks: ci-github-actions

## 1. Workflows

- [x] 1.1 `tools/publish.ps1` with version check; verify: local run produces the ZIP with OutlookMcp.exe, OutlookMcpManager.exe, OutlookMcp.Outlook.dll and without the fake adapter
- [x] 1.2 Rework `build.yml` (versions, timeouts, concurrency, cache, OpenSpec job, env for untrusted values); verify: YAML parse, green PR run
- [ ] 1.3 `release.yml` for tags `vX.Y.Z`; verify: prerelease tag `v0.2.0-rc.1` after owner OK, assets checked with `gh release view`
- [ ] 1.4 `dependabot.yml` for GitHub Actions; verify: file accepted by GitHub (Insights › Dependency graph › Dependabot)

## 2. Docs

- [x] 2.1 CLAUDE.md and README: how releases are made; verify: review

## Workflow follow-up

- After merge: `openspec archive ci-github-actions`.
