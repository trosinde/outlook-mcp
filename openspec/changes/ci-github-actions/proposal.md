# Proposal: ci-github-actions

## Why

The pipeline from milestone 1 works but uses outdated action versions, has no job timeouts, cancels runs on `main`, puts the tag name directly into scripts and spends Windows minutes (counted double in a private repo) on a Node check. The deployment spec already asks for a GitHub release on every tag; that part was still missing.

## What Changes

- `build.yml`: current action majors (checkout v7, setup-dotnet v6, setup-node v7, upload-artifact v7), `timeout-minutes` per job, cancel only superseded PR runs, NuGet cache, OpenSpec validation as its own Linux job, untrusted values only through `env:`, tags no longer trigger it.
- `tools/publish.ps1`: one publish command for CI, release and local use; validates the SemVer version and builds the ZIP with manager, bridge and COM adapter.
- `release.yml`: tag `vX.Y.Z` → build, tests (without real Outlook), ZIP, GitHub release; tags with `-` become prereleases.
- `dependabot.yml`: weekly updates for GitHub Actions only (owner decision of 2026-11-12; NuGet stays manual because of ADR 0006 and the package rule).

## Out of Scope

- Velopack installer, signing switch and update feed (milestone 5; the release then gains the installer asset).
- Dependabot for NuGet.
- Branch protection rules (repository settings, owner).

## Capabilities

No spec change (`skip_specs: true`): the deployment spec already requires CI on Windows and a GitHub release on tags; this change implements the ZIP part of it.

## Impact

Only `.github/` and `tools/publish.ps1`. A tag push now creates a public-to-collaborators GitHub release.
