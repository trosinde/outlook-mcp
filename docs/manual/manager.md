# Outlook MCP Manager

The Manager (`OutlookMcpManager.exe`) runs once per Windows user in the notification area. It holds the connection to
Outlook, checks permissions, asks for approvals and writes the audit log. Every MCP client talks to it through its own
`OutlookMcp.exe`; all clients share the same Manager and the same settings.

## Tray icon

| Icon | Meaning |
|---|---|
| Blue envelope, green dot | Outlook is ready |
| Yellow | Outlook is ready and at least one approval is waiting for you |
| Red | Outlook cannot be used right now; the status line says why |

The Manager checks Outlook at start and every 30 seconds, without ever starting it. The tooltip and the first line of
the menu name the state:

| Status line | What to do |
|---|---|
| Outlook is not running | Start classic Outlook. |
| Only the new Outlook is running – start classic Outlook | Switch **New Outlook** off in Outlook. |
| Classic Outlook is not installed | Install classic Outlook (Microsoft 365 Apps). |
| Outlook has no profile open | Open Outlook with your profile. |
| Outlook asks for access – answer the prompt in Outlook | Answer the security prompt in Outlook. |
| Outlook does not answer – close open dialogs in Outlook | Close open dialogs in Outlook. |

When Outlook is ready, the status line shows the number of connected clients. If `settings.json` was damaged and had
to be reset, the menu says so.

## Tray menu

![Tray menu with Outlook state and the vacation helper](images/tray.png)

The menu opens with a left or right click on the icon. Coloured dots show the state at a glance: green = OK,
yellow = needs your attention, red = cannot be used, grey = off.

| Entry | What it does |
|---|---|
| Title and status line | Dot in the colour of the tray icon, then ready, number of active clients, pending approvals or what is wrong with Outlook |
| **Classic Outlook** | State of the Outlook connection as a coloured label: **OK**, **Not running**, **New Outlook**, **Not installed**, **No profile**, **Prompt open** or **No answer** |
| **Vacation decline** | Mode of the [vacation helper](vacation-decline.md) as a coloured label (**Automatic** green, **Ask** yellow, **Report only** and **Off** grey), below it the last check and the declines today – or the progress while it checks. Click to open its page in the window. |
| **Open manager** | Opens the [main window](#main-window) on Overview (also: double-click on the icon) |
| **Accounts · Tools & permissions · MCP clients · Log · Vacation decline** | Open the window directly on that page |
| **Pending approvals (n)** | Brings all open approval dialogs to the front; a yellow label shows how many are waiting |
| **Read only** ✓ | Blocks every tool that changes something. Clients are told at once and no longer see those tools. The vacation helper only reports. |
| **Vacation decline on** ✓ | Switches the vacation helper on (last mode) or off |
| **Recent declines** | Opens **Log** filtered on the vacation helper |
| **Start with Windows** ✓ | Starts the Manager in the tray when you sign in (registry `HKCU\…\Run`, off by default) |
| **Restart** | Ends the Manager and starts it again, e.g. after Outlook was reinstalled. Connected clients lose the connection: reconnect them (Claude Code: `/mcp`) or restart them. |
| **Exit** | Stops the Manager. Clients get no answers until the next client start launches it again. |

## Approvals

Tools set to **Ask** (by default: sending, replying, sending meeting invitations, cancelling, declining, deleting)
wait for you:

![Approval dialog for sending a mail](images/approval.png)

- A dialog shows which client wants to do what, the tool, sender, recipients and subject.
- At the same time a Windows toast appears with **Approve** and **Reject**. Either one answers the request.
- **View in window** widens the dialog and shows the whole text, e.g. a long mail; the dialog can then be resized.
  The text is only shown, never logged.
- **Always allow for this session (until restart)** approves this tool without asking until the Manager restarts.
- Without an answer the request expires after 120 seconds (see [Settings, data and privacy](data-and-privacy.md)).
  The client then gets `DENIED_BY_USER` and nothing is executed.

## Main window

**Open manager** at the top of the tray menu, or a double-click on the icon, opens the window on **Overview**.
Closing the window only hides it; the server keeps running. Every setting can be changed here; changes apply at once.

| Page | What you do there |
|---|---|
| **Overview** | Outlook and server state as coloured labels, the names of the connected clients, calls today, errors in 24 hours, open approvals, visible accounts, all clients with “active”, “set up” or “not set up” and the button **Connect**, clients seen today. Hints when only the new Outlook runs, Outlook cannot be used, read only is on, or the program folder was moved – then **Register again** updates the clients. |
| **Accounts** | Every mailbox with a switch for **Mail** and **Calendar** (what the AI may see), the **Default sender** for tools that get no account, and **Test connection**. Shared mailboxes of other people are hidden by default. Click **Save**. |
| **MCP clients** | One card per tool – Claude, GitHub Copilot, OpenCode – to set up the server by click or with a prompt, see [MCP clients](#mcp-clients). On the first start a banner offers **Register Claude Code**. |
| **Tools & permissions** | **Allowed**, **Ask** or **Blocked** per group; expand a group to set a single tool differently (badge “differs”, ↺ back to the group). **Read only**, the approval timeout (10–3600 s) and the tools allowed for this session. |
| **Log** | All calls and helper actions, newest first. Filter by text, tool, client, result (OK, errors, denied) and period; details of the selected entry; **Export CSV**. No mail text is stored. |
| **Vacation decline** | The [vacation helper](vacation-decline.md). |
| **Settings** | Start with Windows, how long audit entries are kept, log level (Debug ends after 24 hours), version, **Check for updates** and **Install update**, the folders of program, settings and logs, and **Allowed attachment folders** (the only folders `outlook_mail_save_attachments` may write to; empty by default). |

![Page Overview: Outlook and server state, calls and errors, open approvals, visible accounts, clients seen today](images/page-overview.png)

![Page Accounts: mailboxes with switches for Mail and Calendar and the default sender](images/page-accounts.png)

![Page Tools & permissions: groups with Allowed, Ask or Blocked, one group expanded](images/page-permissions.png)

![Page Log: calls with filters and the details of the selected entry](images/page-log.png)

![Page Settings: start with Windows, retention, log level, version and updates](images/page-settings.png)

The footer shows whether this is the user installation or the portable zip, the version and the update state. The
installed version checks GitHub for a new release at start and every 6 hours. A prerelease installation (for example
2.1.0-rc.1) also gets newer prereleases, a regular one only regular releases. **Install update** first asks; after
**Yes** the running server instances are stopped, the update is installed with settings and audit log kept, and the
Manager restarts in the tray. Your AI clients start the server again on their next call. The portable zip does not update itself: download the new zip from
the releases page.

## MCP clients

For your AI assistant to use the Outlook tools, it must know the server. The page **MCP clients** adds it with one
click or provides a prompt with which the assistant sets itself up.

![Page MCP clients: one card per tool with a toggle between CLI and Desktop, status, entry and setup prompt](images/page-clients.png)

The entry is the same for all clients:

| Item | Value |
|---|---|
| Server name | `outlook` |
| Program | `%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe` (written out in the entry). For the portable version, the path in the extracted folder. For OpenCode in WSL, the same path as `/mnt/c/…`. |
| Argument | none |

The entry contains no account data and no mail address; they stay in your user profile, never in a client
configuration. At the top of the page, “Program” shows the path to the server with **Copy path**. The installed
version notes “The path stays the same after updates. Every change makes a backup of the client file first.” The
portable version notes that the path changes when the folder is moved; then add the server again.

### One card per tool

Each card has a toggle at the top right between the command-line and the desktop variant; it starts on the
command-line side. A dot on each half of the toggle shows the status of that side, so you see both without switching.

| Tool | CLI | Desktop |
|---|---|---|
| Claude | Claude Code | Claude Desktop |
| GitHub Copilot | Copilot CLI | VS Code |
| OpenCode | OpenCode | OpenCode Desktop |

A side shows its name, “CLI” or “Desktop”, the status, where the entry is written, the entry itself, the buttons, the
section “Setup prompt” and the test question.

### Status

| Status | Meaning |
|---|---|
| “set up” | The client has an entry `outlook` for `OutlookMcp.exe`. For OpenCode with the detected format: “set up · format 1.x” or “set up · format 2.x”. |
| “not set up” | No entry yet |
| “check” (yellow) | OpenCode only: the entry `outlook` is under `mcp` and under `mcp` → `servers`. The side shows ““outlook” is under “mcp” and under “mcp” → “servers” – keep one”. |
| “File faulty” (red) | The configuration file of the client is not valid JSON. The Manager then writes nothing into it. |
| “copy to set up” | OpenCode in WSL: the Manager cannot see or write the file in WSL; copy the entry or the prompt. |
| “uses OpenCode config” | OpenCode Desktop: green when OpenCode is set up. |

If the Copilot CLI is not on the PATH, the Copilot CLI side says “Copilot CLI (“copilot”) not found on PATH – copy the
command or write the file.” Writing the file still works.

### One-click setup

| Side | Button | What happens |
|---|---|---|
| Claude Code | **Run** | Runs `claude mcp add --scope user outlook -- "<path>\OutlookMcp.exe"` if the Claude Code CLI is found; an existing entry is replaced. |
| Claude Code | **Copy command** | Copies the same command to the clipboard. Run it in a terminal. |
| Claude Desktop | **Write to config** | Adds the server under `mcpServers` in `%APPDATA%\Claude\claude_desktop_config.json` |
| Copilot CLI | **Write to config** | Adds the server under `mcpServers` in `%USERPROFILE%\.copilot\mcp-config.json` |
| Copilot CLI | **Copy command** | Copies `copilot mcp add outlook -- "<path>\OutlookMcp.exe"` to the clipboard |
| VS Code | **User mcp.json** | Adds the server under `servers` in `%APPDATA%\Code\User\mcp.json`, so it applies to all workspaces |
| VS Code | **Workspace .vscode/mcp.json …** | Asks for a workspace folder and adds the server to its `.vscode\mcp.json` |
| OpenCode (Windows) | **Write to config** | Adds the server to `%USERPROFILE%\.config\opencode\opencode.jsonc` (or `opencode.json`): directly under `mcp` for OpenCode 1.x, under `mcp` → `servers` for 2.x. The Manager takes the format the file already uses; a new file gets 1.x. |
| OpenCode (Windows, WSL) | **Copy JSON** | Copies the entry. With “OpenCode runs in: WSL” it uses the `/mnt/c/…` path. |
| OpenCode Desktop | **Copy config path** | OpenCode Desktop has no configuration of its own: it uses the configuration of the OpenCode server it connects to (Windows or WSL). |
| All with an entry | **Remove** | Takes the entry `outlook` out again (VS Code: from the user file; OpenCode: from both levels). Not available for WSL. |

When writing to a file:

- The Manager only changes its own entry `outlook`. Other servers, settings and comments stay and are never moved.
- It first makes a backup next to the file: `<file>.outlook-mcp-backup-<YYYYMMDDhhmmss>`.
- The line at the bottom of the page then says “Added to …” with the file and the backup. If it cannot write, it says
  “Not added.” with the reason.

Then restart the client so it loads the server.

### Setup prompt

Each side with an entry has the section “Setup prompt”. The text is folded; **Show prompt** unfolds it, **Hide prompt**
folds it again. **Copy prompt** copies the full text in both states. Paste it into the assistant; the assistant then
sets up the server itself.

| Side | Where to paste | What the prompt asks for |
|---|---|---|
| Claude Code | “Paste into Claude Code” | Run `claude mcp add …`, remove an existing entry first, check the result with `claude mcp list` |
| Claude Desktop | “for an assistant with file access (e.g. Claude Code)” | Edit `claude_desktop_config.json`, add or replace the entry under `mcpServers`, then restart Claude Desktop |
| Copilot CLI | “Paste into Copilot CLI” | Run `copilot mcp add …`, replace an existing entry in `~/.copilot/mcp-config.json`, check the result with `copilot mcp list` |
| VS Code | “Paste into Copilot Chat in agent mode” | Add or replace the entry under `servers` in the user file `mcp.json`, then open “MCP: List Servers” in VS Code and start `outlook` |
| OpenCode | “Paste into OpenCode” | Run `opencode --version` first, then add or replace the entry directly under `mcp` (1.x) or under `mcp` → `servers` (2.x), move no other servers, then restart OpenCode. With WSL the prompt names `~/.config/opencode/opencode.json` and the `/mnt/c/…` path. |

Prompts that edit a file ask the assistant to back it up first, change nothing else (no tokens, headers or other
servers either) and keep the JSON valid. No prompt contains account data or a mail address, so you can pass them on
safely.

### Test question

After restarting the client, ask the question shown on each side:

> Which unread mails from today need an answer from me?

If there is no answer:

- Was the client really restarted? Many clients load their servers only at start.
- Does the side show “set up”? If not, add it again.
- Is classic Outlook running? The tray icon must not be red.
- Does the call appear in the **Log**? More causes are in [Troubleshooting](troubleshooting.md).
