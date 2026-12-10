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
| **Vacation decline** | Mode of the [vacation helper](vacation-decline.md) as a coloured label (**Automatic** green, **Ask** yellow, **Report only** and **Off** grey), below it the last check and the declines today – or the progress while it checks. Click to open its page. |
| **Pending approvals (n)** | Brings all open approval dialogs to the front; a yellow label shows how many are waiting |
| **Read only** ✓ | Blocks every tool that changes something. Clients are told at once and no longer see those tools. The vacation helper only reports. |
| **Vacation decline on** ✓ | Switches the vacation helper on (last mode) or off |
| **Recent declines** | Opens the page of the vacation helper; it lists the last declines from the audit log |
| **Start with Windows** ✓ | Starts the Manager in the tray when you sign in (registry `HKCU\…\Run`, off by default) |
| **Exit** | Stops the Manager. Clients get no answers until the next client start launches it again. |

## Approvals

Tools set to **Ask** (by default: sending, replying, sending meeting invitations, cancelling, declining, deleting)
wait for you:

![Approval dialog for sending a mail](images/approval.png)

- A dialog shows which client wants to do what, the tool, sender, recipients and subject.
- At the same time a Windows toast appears with **Approve** and **Reject**. Either one answers the request.
- **Always allow for this session (until restart)** approves this tool without asking until the Manager restarts.
- Without an answer the request expires after 120 seconds (see [Settings, data and privacy](data-and-privacy.md)).
  The client then gets `DENIED_BY_USER` and nothing is executed.

## Settings window

The full window (overview, accounts, MCP clients, tools and permissions, log, settings) is planned for the next
milestone. Until then the settings are changed in `settings.json`, see
[Settings, data and privacy](data-and-privacy.md). The page **Vacation decline** is already available as its own
window from the tray menu.
