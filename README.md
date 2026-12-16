<div align="center">

# Outlook MCP Manager

**Your Outlook for your AI assistant – you decide what it may do.**

<img src="docs/assets/hero.png" width="860" alt="Outlook MCP Manager: the page Vacation decline with the vacation found, the invitations in it and the preview of the decline text, and the pop-up that asks before an invitation is declined">

</div>

You no longer want to search mails, sort categories and juggle appointments by hand but simply ask – in Claude Code,
Claude Desktop, OpenCode or VS Code with GitHub Copilot. Outlook MCP Manager connects your AI assistant to **classic
Outlook on your own computer**: mails, categories and calendar. No cloud service, no admin rights, and nothing is sent,
deleted or declined unless you allowed it.

> **Status:** the newest version is under [Releases](https://github.com/trosinde/outlook-mcp/releases/latest) – with
> setup, portable version and the manual as PDF.

## Why Outlook MCP Manager

### Ask instead of searching

The assistant reads accounts, mails (by folder, category, sender, date), categories with counts, appointments and the
free/busy times of colleagues, and finds a free slot for a meeting. It prepares drafts, replies, categories, follow-up
flags and meeting drafts – without sending anything.

### You decide what the AI may do

Sending, replying, invitations, declining and deleting are set to **Ask**: a dialog and a Windows toast show which
client wants to do what, with sender, recipients and subject. Nothing happens until you click **Approve**. Every tool
can be **Allowed**, **Ask** or **Blocked**, and **Read only** in the tray menu stops every change with one click.

<img src="docs/assets/feature-approval.png" width="480" alt="Approval dialog: Claude Code wants to send a mail to max.muster@example.com with the subject Angebot Projekt X">

### Invitations in your vacation declined for you

Mark your vacation in your own calendar – with a category such as “Ferien” or a tag such as `#ferien`. The Manager
finds invitations of others in that time and declines them with your text: report only, ask first, or automatically.
Your own appointments are never touched.

<img src="docs/assets/feature-vacation.png" width="720" alt="Page Vacation decline: mode Ask, rules for category Ferien and tag #ferien, decline template with placeholders, vacation 14.12.–25.12. found, four open invitations, preview of the decline text and the last declines from the log">

Before each decline in mode **Ask**, a pop-up shows the invitation and lets you change the text:

<img src="docs/assets/feature-ask.png" width="480" alt="Pop-up Decline the invitation in your vacation: invitation Review Architektur from Max Muster on 16.12., editable decline text, buttons Reject and Send decline">

### One window for everything

**Open manager** in the tray opens the window with all settings – no JSON to edit:

- **Overview** – Outlook state, connected clients, calls and errors today, open approvals, hints what to do
- **Accounts** – which mailboxes and calendars the AI may see, and the default sender
- **MCP clients** – one card each for Claude, GitHub Copilot and OpenCode, CLI or Desktop: set up with one click (with
  a backup of the client's file) or copy a ready prompt, also for OpenCode in WSL
- **Tools & permissions** – Allowed, Ask or Blocked per group and per tool, Read only, approval timeout
- **Log** – every call with filters, details and CSV export
- **Vacation decline** – rules, mode, decline template and the invitations found in your vacation
- **Settings** – start with Windows, retention, log level, version and update

| | |
|---|---|
| <img src="docs/assets/feature-clients.png" width="420" alt="Page MCP clients: one card each for Claude, GitHub Copilot and OpenCode with a toggle between CLI and Desktop, status, entry and setup prompt"> | **MCP clients** – register your assistant with one click. A backup of the client's file is made first; other entries stay as they are. |
| <img src="docs/assets/feature-permissions.png" width="420" alt="Page Tools &amp; permissions: groups with Allowed, Ask or Blocked, one group expanded with its single tools, Read only and the approval timeout"> | **Tools & permissions** – Allowed, Ask or Blocked per group, a single tool differently where you need it. |

### Always in sight

The tray icon shows the state of Outlook at a glance – green when ready, yellow when an approval is waiting for you, red
when Outlook is not running or cannot be reached. Every call is in the audit log – metadata only, never mail texts.

<img src="docs/assets/feature-tray.png" width="300" alt="Tray menu: Outlook MCP Manager ready, Read only, pending approvals, vacation decline with last check, Start with Windows, Exit">

## Before and after

**Before:** open Outlook, scroll through the inbox, open every mail from the project, copy the important points
together.

**After:** one question to the assistant:

```text
Summarise the mails with category Project X from this week and draft a reply to Max Muster.
```

More examples:

- “When are Max and I both free for an hour next week?”
- “Create a meeting draft with the team for Tuesday 10:00, but don't send it.”
- “Show the five newest unread mails and flag the ones that need an answer.”

## Get started

1. **Download and install** – download `OutlookMcp-win-Setup.exe` from the
   [newest release](https://github.com/trosinde/outlook-mcp/releases/latest) and start it with a double-click. No
   admin prompt appears; the Manager then starts in the notification area of the taskbar.
2. **Start classic Outlook** – the new Outlook has no interface for other programs.
3. **Connect your assistant** – on the first start the Manager opens the page **MCP clients**: click **Run**
   for Claude Code or **Write to config** for Claude Desktop, Copilot CLI and OpenCode. Or by hand, for example Claude Code:

   ```powershell
   claude mcp add outlook --scope user -- "%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe"
   ```

   Other clients: [manual, chapter Installation](docs/manual/installation.md).
4. **Test** – ask your assistant: “Which Outlook accounts do you know?”

It also works without installing: extract `OutlookMcp-<version>-portable.zip` into a folder of its own and start
`OutlookMcpManager.exe` (without automatic updates).

## Learn more

- **Manual** – as PDF `OutlookMcp-Manual-<version>.pdf` in the
  [newest release](https://github.com/trosinde/outlook-mcp/releases/latest) and in the program folder; source in
  [docs/manual](docs/manual/README.md)
- **Tools** – all tools with what they do: [manual, chapter Tools](docs/manual/tools.md)
- **Vacation decline** – rules, modes and template: [manual, chapter Vacation decline](docs/manual/vacation-decline.md)
- **Security and data** – [Data and privacy](docs/manual/data-and-privacy.md) · [SECURITY.md](SECURITY.md)
- **Problems** – [Troubleshooting](docs/manual/troubleshooting.md)
- **Development** – build, tests and release: [docs/developer.md](docs/developer.md)
- **Concept** (German) – goals, parts, permissions, window and data in one place:
  [docs/konzept/outlook-mcp-konzept.md](docs/konzept/outlook-mcp-konzept.md)

## Roadmap

Done:

- **MCP server** – 25 tools for mails, categories, calendar and free/busy of classic Outlook
- **Attachments** – save the attachments of a mail into folders you allow and read their text (txt, md, csv, docx,
  xlsx, pptx, pdf); every mail shows its conversation id and last change
- **Permissions and approvals** – “Allowed”, “Ask”, “Blocked” per tool, approval by dialog and toast, Read only
- **Tray manager** – Outlook state in colour, approvals, autostart, restart
- **Vacation decline** – invitations in your vacation declined after rules, with your text
- **Windows packages** – signed per-user setup without admin rights, portable ZIP, manual as PDF
- **Manager window** – overview, accounts, MCP clients with one-click setup, tools and permissions, log, settings,
  update from the window

Every change is first described in [`openspec/changes/`](openspec/changes) and then implemented – see the
[developer guide](docs/developer.md).

## Project

Privacy: everything stays on your computer – the server only talks to your local classic Outlook, never starts it,
has no telemetry and never logs mail texts. Releases are signed (`CN=Outlook MCP Manager`) and come with SHA-256
checksums.
· [Contributing](CONTRIBUTING.md) · [Report a vulnerability](SECURITY.md) · License: [MIT](LICENSE)
