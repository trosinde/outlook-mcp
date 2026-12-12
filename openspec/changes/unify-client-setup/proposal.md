## Why

The page MCP clients treats Claude Code, Claude Desktop, VS Code and OpenCode as four unrelated cards. GitHub Copilot
CLI is missing, OpenCode is only offered for WSL, and the setup prompt can be copied but not read before. AzDO MCP
solved this with its change `unify-client-setup` (release v2.8.0) and is the template for all MCP servers of the
family. The owner asked on 2026-12-12 to make this page the same: texts, states, prompt rules and behaviour 1:1, only
product name, server name, program path, secrets and test question are those of this server.

## What Changes

- **Three tool cards** – Claude, GitHub Copilot, OpenCode – each with a toggle between command line and desktop:
  "Claude Code | Claude Desktop", "Copilot CLI | VS Code", "OpenCode | OpenCode Desktop". A status dot on both halves;
  the card starts on the command-line side.
- **GitHub Copilot CLI** (new): entry in `%USERPROFILE%\.copilot\mcp-config.json`, command
  `copilot mcp add outlook -- "<exe>"`, detection, setup prompt.
- **OpenCode on Windows** (new) in addition to WSL, with the switch "Windows | WSL". The format 1.x (`mcp`) or 2.x
  (`mcp` → `servers`) is detected and the entry is written on the level the file uses. Other servers are never moved.
  "check" only when the entry is on both levels.
- **OpenCode Desktop**: no configuration of its own, only status and explanation.
- **Setup prompt** visible but folded ("Show prompt" / "Hide prompt"); "Copy prompt" works while folded.
- **VS Code**: the entry can also go into a workspace (`.vscode\mcp.json`), as in AzDO MCP.
- **Test question** per side replaces the list "Try it".
- **Overview** lists all clients with "active", "set up" or "not set up" and the link "Connect".
- **Remove** and the welcome banner stay; the banner is a card above the tool cards.

Owner approval 2026-12-12, including the deviations in `design.md`; archive in the same pull request.

## Capabilities

### New Capabilities
- `client-setup`: supported clients, entries, formats, backup, setup prompts, test question, remove.

### Modified Capabilities
- `ui`: layout of the page MCP clients, client list on the Overview.

## Impact

- Core (tests first): `Clients/ClientSetup.cs`.
- Manager: `Pages/ClientsViewModel.cs`, `Pages/ClientsView.xaml`, `Pages/OverviewViewModel.cs`,
  `Pages/OverviewView.xaml`, `Resources/Strings.resx`.
- Tests, manual (`manager.md`, `troubleshooting.md`), README, CHANGELOG, screenshots, UI proposal artboard 3.
- No new package, no change to the server, the bridge or the tools.

## Acceptance criteria (spec section 9)

Contributes to: «Claude Code findet … alle erlaubten Tools und ruft sie erfolgreich auf» (registration) and «ZIP-Variante
… aus einem beliebigen Ordner» (entries use the actual folder). New criteria in `client-setup`.

## Out of scope

- Writing into the WSL file system.
- Running `copilot mcp add` from the Manager: the command is copied or the file is written directly.
- Detecting or removing entries in workspace files (`.vscode\mcp.json`).
- Updating the claude.ai design canvas (owner).
