# Proposal

## Why

All MCP servers of the family (AzDO, SonarQube, Dependency-Track, Polarion, ServiceNow, Outlook, Intranet) shall find,
offer and install updates the same way; Polarion MCP sets the form. Here the Manager already checks at start and every six hours, but **Install update** installs at once without asking, and a prerelease installation is never offered newer prereleases.

## What changes

- **Install update** (footer and Settings) asks first with a yes/no question that names both versions.
- A prerelease installation also follows prereleases (`UpdatePolicy.IncludePrereleases`).
- Decision 0023 and the manual describe this.

## Impact

- New `src/OutlookMcp.Core/Updates/UpdatePolicy.cs` with tests `UpdatePolicyTests`; `src/OutlookMcp.Manager/Hosting/UpdateService.cs`, `Shell/MainViewModel.cs`, `Pages/SettingsViewModel.cs`, `Resources/Strings.resx`, `docs/manual/manager.md`, `docs/decisions/0023-update-standard.md`.
- Spec `deployment`: requirement "Update from the window".
