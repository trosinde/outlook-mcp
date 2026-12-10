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
| **Overview** | Outlook and server state as coloured labels, the names of the connected clients, calls today, errors in 24 hours, open approvals, visible accounts, clients seen today. Hints when only the new Outlook runs, Outlook cannot be used, read only is on, or the program folder was moved – then **Register again** updates the clients. |
| **Accounts** | Every mailbox with a switch for **Mail** and **Calendar** (what the AI may see), the **Default sender** for tools that get no account, and **Test connection**. Shared mailboxes of other people are hidden by default. Click **Save**. |
| **MCP clients** | **Register** writes the entry `outlook` into Claude Desktop or VS Code, or runs `claude mcp add` for Claude Code. A backup copy of the client's file is made first, other entries stay as they are, and a damaged file is not touched. **Remove** takes the entry out again. **Copy** and **Copy prompt** give the snippet or a ready prompt, e.g. for OpenCode in WSL. On the first start a banner offers **Register Claude Code**. |
| **Tools & permissions** | **Allowed**, **Ask** or **Blocked** per group; expand a group to set a single tool differently (badge “differs”, ↺ back to the group). **Read only**, the approval timeout (10–3600 s) and the tools allowed for this session. |
| **Log** | All calls and helper actions, newest first. Filter by text, tool, client, result (OK, errors, denied) and period; details of the selected entry; **Export CSV**. No mail text is stored. |
| **Vacation decline** | The [vacation helper](vacation-decline.md). |
| **Settings** | Start with Windows, how long audit entries are kept, log level (Debug ends after 24 hours), version, **Check for updates** and **Install update**, the folders of program, settings and logs. |

![Page Overview: Outlook and server state, calls and errors, open approvals, visible accounts, clients seen today](images/page-overview.png)

![Page Accounts: mailboxes with switches for Mail and Calendar and the default sender](images/page-accounts.png)

![Page MCP clients: Claude Code, Claude Desktop, VS Code and OpenCode with Register, Remove and Copy prompt](images/page-clients.png)

![Page Tools & permissions: groups with Allowed, Ask or Blocked, one group expanded](images/page-permissions.png)

![Page Log: calls with filters and the details of the selected entry](images/page-log.png)

![Page Settings: start with Windows, retention, log level, version and updates](images/page-settings.png)

The footer shows whether this is the user installation or the portable zip, the version and the update state. The
installed version checks GitHub for a new release at start and every 6 hours; **Install update** downloads it, keeps
settings and audit log and restarts the Manager. The portable zip does not update itself: download the new zip from
the releases page.
