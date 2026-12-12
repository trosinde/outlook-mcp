# client-setup Specification

## Purpose
Lets the user register OutlookMcp.exe in the supported MCP clients with one click or with a prompt for an AI assistant, without putting account data or mail addresses into a client configuration.

## Requirements

### Requirement: Supported clients
The Manager SHALL support three tools, each with a command-line and a desktop variant: Claude (Claude Code, Claude Desktop), GitHub Copilot (Copilot CLI, VS Code) and OpenCode (OpenCode, OpenCode Desktop). For Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode it SHALL detect whether an `outlook` entry pointing to `OutlookMcp` exists and show "set up" or "not set up".

#### Scenario: Detect existing entry
- **WHEN** `claude_desktop_config.json` contains a server entry `outlook` pointing to `OutlookMcp.exe`
- **THEN** Claude Desktop shows "set up"

#### Scenario: Copilot CLI detected
- **WHEN** `%USERPROFILE%\.copilot\mcp-config.json` contains `mcpServers` → `outlook` pointing to `OutlookMcp.exe`
- **THEN** Copilot CLI shows "set up"

#### Scenario: Other server with the same name
- **WHEN** the entry `outlook` starts another program
- **THEN** the client shows "not set up" and "Remove" is disabled

### Requirement: Server entry content
Every written entry SHALL use the server name `outlook` and the path of the actual `OutlookMcp.exe` (installed: `%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe`, expanded) without arguments, and SHALL contain no account data, no mail address and no environment secret.

#### Scenario: No secrets in client config
- **WHEN** an entry is written for any client
- **THEN** the entry contains no account name and no mail address

### Requirement: Claude Code
For Claude Code the Manager SHALL offer "Copy command" (`claude mcp add --scope user outlook -- "<exe>"`) and "Run", which runs the command if the `claude` CLI is found and replaces an existing entry.

#### Scenario: CLI missing
- **WHEN** "Run" is clicked and `claude` is not on PATH
- **THEN** the Manager says the CLI was not found and the command stays copyable

### Requirement: File-based clients
For Claude Desktop (`%APPDATA%\Claude\claude_desktop_config.json`), Copilot CLI (`%USERPROFILE%\.copilot\mcp-config.json`), OpenCode (`%USERPROFILE%\.config\opencode\opencode.jsonc` or `opencode.json`) and VS Code (user `%APPDATA%\Code\User\mcp.json` or workspace `.vscode\mcp.json`) the Manager SHALL add or update only its own entry and keep all other content.

#### Scenario: Keep other servers
- **WHEN** the Claude Desktop config already lists other MCP servers
- **THEN** after writing they are unchanged and `outlook` is added

#### Scenario: JSONC comments kept
- **WHEN** `opencode.jsonc` contains comments
- **THEN** the comments are still present after writing

### Requirement: Backup before writing
Before changing a client file the Manager SHALL save a copy next to it named `<file>.outlook-mcp-backup-<yyyyMMddHHmmss>`.

#### Scenario: Backup created
- **WHEN** an entry is written to or removed from an existing file
- **THEN** a backup with the original content exists

#### Scenario: Invalid client file
- **WHEN** the client file is not valid JSON
- **THEN** the side shows "File faulty", and the Manager does not write and reports the parse error

### Requirement: Remove an entry
Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode on Windows SHALL offer "Remove", enabled when the entry exists. It SHALL remove only the entry `outlook`; for OpenCode on every level where it points to `OutlookMcp`.

#### Scenario: Remove from OpenCode
- **WHEN** `outlook` is under `mcp` and under `mcp` → `servers` and the user clicks "Remove"
- **THEN** both entries are gone, other servers are unchanged and OpenCode shows "not set up"

### Requirement: GitHub Copilot CLI
For Copilot CLI the Manager SHALL offer "Write to config", which writes `{"type":"local","command":"<exe>","args":[],"tools":["*"]}` under `mcpServers` → `outlook` in `%USERPROFILE%\.copilot\mcp-config.json`, and "Copy command" (`copilot mcp add outlook -- "<exe>"`). When `copilot` is not on PATH the side SHALL say so; writing the file SHALL still work.

#### Scenario: Write without the CLI
- **WHEN** `copilot` is not on PATH and "Write to config" is clicked
- **THEN** the entry is written and the hint “Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.” is shown

### Requirement: OpenCode configuration format
The Manager SHALL detect the OpenCode format from the existing file (2.x when `mcp` holds an object `servers`, otherwise 1.x), write the entry on that level (1.x: `mcp` → `outlook`, 2.x: `mcp` → `servers` → `outlook`), never move other servers, and show "set up · format 1.x" or "set up · format 2.x".

#### Scenario: New file
- **WHEN** there is no OpenCode configuration and the entry is written
- **THEN** `outlook` is directly under `mcp` and the status is "set up · format 1.x"

#### Scenario: 2.x file
- **WHEN** `opencode.json` contains `"mcp": { "servers": { "other": { … } } }` and the entry is written
- **THEN** `outlook` is added under `mcp` → `servers`, `other` is unchanged and the status is "set up · format 2.x"

### Requirement: OpenCode entry on both levels
When the `outlook` entry exists both under `mcp` and under `mcp` → `servers`, the OpenCode side SHALL show "check" (yellow) with the hint ““outlook” is under “mcp” and under “mcp” → “servers” – keep one”. A `servers` key under `mcp` alone SHALL NOT be reported.

#### Scenario: Entry on both levels
- **WHEN** `outlook` is under `mcp` and under `mcp` → `servers`
- **THEN** the OpenCode side shows "check" and the hint

### Requirement: OpenCode in WSL
The OpenCode side SHALL offer a switch "Windows | WSL". For WSL it SHALL show the entry with the program path as `/mnt/<drive>/…`, the location `~/.config/opencode/opencode.json (in WSL)`, the status "copy to set up", only the action "Copy JSON", and a WSL setup prompt; the Manager SHALL NOT write into WSL.

#### Scenario: WSL path
- **WHEN** the program path is `C:\Users\max.muster\AppData\Local\OutlookMcp\current\OutlookMcp.exe` and WSL is chosen
- **THEN** the entry uses `/mnt/c/Users/max.muster/AppData/Local/OutlookMcp/current/OutlookMcp.exe`

### Requirement: OpenCode Desktop
The OpenCode Desktop side SHALL show no entry and no prompt, but the text “No config of its own: uses the configuration of the OpenCode server it connects to (Windows or WSL).” and the status of the OpenCode side.

#### Scenario: Desktop mirrors the CLI status
- **WHEN** OpenCode is set up
- **THEN** OpenCode Desktop shows "uses OpenCode config" in green

### Requirement: Setup prompt per client
For Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode (Windows and WSL) the Manager SHALL provide a setup prompt in English for an AI assistant. It SHALL name the server name `outlook` and the program path. For clients set up through a file it SHALL also name the config location and the exact entry, and SHALL ask to back up the file first, keep all other content and write valid JSON.

#### Scenario: Claude Code prompt
- **WHEN** the Claude Code prompt is shown
- **THEN** it asks to run `claude mcp add --scope user outlook -- "<exe>"` and to check the result with `claude mcp list`

#### Scenario: Copilot CLI prompt
- **WHEN** the Copilot CLI prompt is shown
- **THEN** it asks to run `copilot mcp add outlook -- "<exe>"`, to replace an existing entry in `~/.copilot/mcp-config.json` and to check the result with `copilot mcp list`

#### Scenario: OpenCode prompt checks the version
- **WHEN** the OpenCode prompt is shown
- **THEN** it asks to run `opencode --version` first, names the entry `"outlook": {"type":"local","command":["<exe>"],"enabled":true}`, puts it directly under “mcp” for OpenCode 1.x and under “mcp” → “servers” for 2.x, and tells the assistant not to move other servers between the two levels

#### Scenario: Claude Desktop prompt for an assistant with file access
- **WHEN** the Claude Desktop prompt is shown
- **THEN** it is marked "for an assistant with file access (e.g. Claude Code)" and names `claude_desktop_config.json` with the `mcpServers` entry

### Requirement: Prompt content rules
A setup prompt SHALL contain no account name and no mail address. It SHALL tell the assistant not to add account data or mail addresses (command-line clients) or not to change tokens, headers or other servers (file-based clients).

#### Scenario: No secrets in prompts
- **WHEN** mail accounts are set up in Outlook
- **THEN** none of the prompts contains an account name or a mail address

### Requirement: Test question
Each side with a setup prompt SHALL show a test question for after the client restart: “Which unread mails from today need an answer from me?”.

#### Scenario: Test question shown
- **WHEN** the Copilot CLI side is shown
- **THEN** it reads "Test question after the restart: “Which unread mails from today need an answer from me?”"
