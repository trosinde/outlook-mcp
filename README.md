# Outlook MCP Server

Gives AI agents (Claude Code, Claude Desktop, OpenCode, VS Code / Copilot) controlled access to **classic Outlook on
your own computer** – mails, categories and calendar – without administrator rights, without a cloud service and
without changing anything you did not allow.

- **Read:** accounts, mails (filter by folder, category, sender, date), categories with counts, appointments,
  free/busy of colleagues, free slots for a meeting.
- **Prepare:** drafts (also as a reply), categories, follow-up flags, appointments, meeting drafts – all without
  sending anything.
- **Act, only after you approved:** send, reply, send invitations, cancel or decline meetings, delete. A dialog and a
  Windows toast show who wants to do what; nothing happens until you click **Approve**.

The tray app **Outlook MCP Manager** runs in the notification area, holds the connection to Outlook and keeps you in
control: **Read only** with one click, every tool **Allowed**, **Ask** or **Blocked**, and an audit log of every call.

> **Status:** milestone 3 of 5. All 24 tools, permissions, approvals by dialog and toast, read only and the audit log
> are done. The settings window (overview, accounts, MCP clients, tools and permissions, log) follows in milestone 4.
> Releases ship a per-user setup, a portable zip and the manual as PDF.
>
> **[Manual](docs/manual/README.md)** – installation, the Manager, all tools, settings and privacy, troubleshooting.

## Set up

1. Download `OutlookMcp-win-Setup.exe` from the [Releases](https://github.com/trosinde/outlook-mcp/releases) and run
   it – no admin rights; it installs `OutlookMcpManager.exe` and `OutlookMcp.exe` for your Windows user. Or use the
   portable zip ([installation](docs/manual/installation.md)).
2. Start classic Outlook.
3. Register the server in your MCP client, e.g. Claude Code:

   ```powershell
   claude mcp add outlook --scope user -- "%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe"
   ```

   The client starts the Manager by itself when it is not running.

## Example prompts

- “Summarise my unread mails from today.”
- “Show the five newest mails with category *Project X*.”
- “Draft a reply to the last mail from Max Muster and say I can do Thursday.”
- “When are Max and I both free for an hour next week?”
- “Create a meeting draft with the team for Tuesday 10:00, but don't send it.”

## Safety

- Sending, replying, invitations and deleting are set to **Ask** by default; every tool can be **Allowed**, **Ask**
  or **Blocked**, and **Read only** blocks every change at once. Blocked tools are not even offered to the AI.
- The server never starts Outlook, only talks to the local classic Outlook, has no telemetry and never logs mail texts.
- Every call is recorded in an audit log under `%LOCALAPPDATA%\OutlookMcpData` (mail texts are not stored).
- Releases are signed (`CN=Outlook MCP Manager`, see [SECURITY.md](SECURITY.md)) and come with SHA-256 checksums.

## Development

See the [developer guide](docs/developer.md) and [CONTRIBUTING.md](CONTRIBUTING.md). Specs live in
[`openspec/`](openspec/), decisions in [`docs/decisions/`](docs/decisions/).

## Licence

[MIT](LICENSE)
