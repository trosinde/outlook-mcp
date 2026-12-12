## Context

Reference: trosinde/AzDO-mcp, change `unify-client-setup` (2026-12-12). Where this document is silent, the reference
implementation decides. Artboard: `docs/ui-proposal/Clients.dc.html`.

## Decisions

### D1 Tool cards
`ClientsViewModel.Tools` holds three `ToolCard`s with a `Cli` and a `Desktop` side (`ClientCard`), `IsDesktop` and
`Active`. `Cards` stays the flat list of the five configurable sides (Claude Code, Claude Desktop, Copilot CLI,
VS Code, OpenCode). OpenCode Desktop is a `ClientCard` without `Kind` (`IsInfoOnly`) that mirrors the OpenCode status.

### D2 Kinds
`ClientKind` gets `CopilotCli` and `OpenCode`; `OpenCodeWsl` stays for entry, snippet and prompt of the WSL variant.
`DetectAll` returns the five sides. `OpenCodeWsl` is not listed: the Manager cannot see its file.
Alternative: a flag on `OpenCode` as in the reference – rejected, the kind already exists here and is tested.

### D3 Entries without argument
`OutlookMcp.exe` takes no argument, so `--stdio` of the reference is left out: `"args": []`, OpenCode
`"command": ["<exe>"]`.

### D4 Detection
An entry counts when it is named `outlook` and points to `OutlookMcp`, as in the reference. Before, any entry named
`outlook` counted. Another server that happens to use this name is therefore "not set up", and Remove does not offer
to delete it.

### D5 OpenCode format
`OpenCodeFormat` V1 = directly under `mcp`, V2 = under `mcp` → `servers`. V2 when `mcp.servers` is an object, else V1,
also for a new file. The entry is written on that level. Entry on both levels → "check" with the hint to keep one.

### D6 Remove
Removes only `outlook`, after a backup; for OpenCode on every level where it points to `OutlookMcp`. Enabled when the
entry exists. Not offered for WSL and OpenCode Desktop. The reference has no Remove (only its artboard shows it).

### D7 Status of a moved folder
The page shows the states of the reference only, so the label "Old folder" goes. The spec "Moved folder is detected"
is unchanged: the Overview still shows the hint and "Register again", now also for Copilot CLI and OpenCode.
Alternative: keep "Old folder" as a sixth state – rejected, the states shall be the same in the whole family.

### D8 Claude Code "Run"
As today, an existing entry is removed first, because `claude mcp add` fails when the name exists. The reference only
runs the command. The button of the welcome banner does the same as "Run".
The old spec promised a backup of the Claude Code file; the code never made one, because the `claude` program writes its
own file. The delta drops that promise.

### D9 Result messages
The texts of the reference ("Added to …", "Backup: …", "Restart the client so it loads the server.", "The file was not
changed.") appear in the message line of the page, where this Manager already shows results, not in a message box.

### D10 Prompts and secrets
Prompts are built from the same entry the one-click write uses. The sentence about secrets reads "Do not add any
account data or mail addresses – Outlook MCP Manager manages them." The file rules keep "no tokens, headers or other
servers either", because they protect the entries of other servers.

### D11 Portable version
Installed: "The path stays the same after updates. …". Portable: "Portable: the path changes when the folder is moved –
then add the server again. …", as in the reference. The portable zip itself is unchanged.

### D12 Overview
Section "Clients" with one row per side of D1: "active" when a connected client's handshake name matches, else
"set up" or "not set up", and the link "Connect". The connected names and "Clients seen today" stay.

## Risks

- Copilot CLI and OpenCode 2.x are only tested against files, not against the real programs → owner task.
- The page itself can only be tested on Windows (CI).
