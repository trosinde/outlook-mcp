# Outlook MCP Manager

The Manager (`OutlookMcpManager.exe`) runs once per Windows user in the notification area. It holds the connection to
Outlook, checks permissions, asks for approvals and writes the audit log. Every MCP client talks to it through its own
`OutlookMcp.exe`; all clients share the same Manager and the same settings.

## Tray icon

| Icon | Meaning |
|---|---|
| Blue envelope, green dot | Ready |
| Yellow | At least one approval is waiting for you |

The tooltip and the first line of the menu show the state and the number of connected clients. If `settings.json`
was damaged and had to be reset, the menu says so.

## Tray menu

| Entry | What it does |
|---|---|
| Status line | Ready, number of active clients, or pending approvals |
| **Pending approvals (n)** | Brings all open approval dialogs to the front |
| **Read only** | Blocks every tool that changes something. Clients are told at once and no longer see those tools. |
| **Start with Windows** | Starts the Manager in the tray when you sign in (registry `HKCU\…\Run`, off by default) |
| **Exit** | Stops the Manager. Clients get no answers until the next client start launches it again. |

## Approvals

Tools set to **Ask** (by default: sending, replying, sending meeting invitations, cancelling, declining, deleting)
wait for you:

- A dialog shows which client wants to do what, the tool, sender, recipients and subject.
- At the same time a Windows toast appears with **Approve** and **Reject**. Either one answers the request.
- **Always allow for this session (until restart)** approves this tool without asking until the Manager restarts.
- Without an answer the request expires after 120 seconds (see [Settings, data and privacy](data-and-privacy.md)).
  The client then gets `DENIED_BY_USER` and nothing is executed.

## Settings window

The full window (overview, accounts, MCP clients, tools and permissions, log, settings) is planned for the next
milestone. Until then the settings are changed in `settings.json`, see
[Settings, data and privacy](data-and-privacy.md).
