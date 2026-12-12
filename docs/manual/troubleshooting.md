# Troubleshooting

## Error codes

| Code | Cause | Fix |
|---|---|---|
| `OUTLOOK_NOT_RUNNING` | Classic Outlook is not running, or it was closed during a call. The server never starts Outlook itself. | Start classic Outlook. The next call works without restarting anything. |
| `NEW_OUTLOOK_UNSUPPORTED` | Only the new Outlook is running, or classic Outlook is not installed. | Switch back to classic Outlook (toggle **New Outlook** off in Outlook). |
| `SECURITY_PROMPT` | Outlook shows a security prompt ("A program is trying to access…") or denied access. | Answer the prompt in Outlook with **Allow**. If it keeps appearing, ask your IT about the programmatic access setting of Outlook. |
| `OUTLOOK_BUSY` | Outlook did not answer within 30 seconds, usually because a dialog is open in Outlook. | Close open dialogs in Outlook and try again. |
| `NOT_FOUND` | The item, folder or account does not exist, was moved, or is hidden from the AI. | List again to get a fresh id; check the account name. |
| `INVALID_ARGUMENT` | A parameter is missing or wrong. The message names it. | Usually the client corrects itself. For meetings, the message says whether to use `cancel` or `decline`. |
| `DENIED_BY_POLICY` | The tool is blocked in the settings. | Change its level in `settings.json` if you want to allow it. |
| `DENIED_BY_USER` | You rejected the approval, or it expired. | Approve in the dialog or toast within the timeout. |

## The tray icon is red

The status line in the tray menu names the reason, see [Outlook MCP Manager](manager.md). The icon turns green
within 30 seconds after the cause is fixed.

## The vacation helper does not decline

- Check the mode on the page **Vacation decline**: Off and Report only never send; Read only switches to Report only.
- The page lists the vacation it found. If none is listed, check the rule: the appointment must be your own, without
  other attendees, and match the category or tag (and the all-day / out-of-office condition, if set).
- Only invitations that **start** inside the vacation and lie within the look ahead are declined.
- If Outlook shows a security prompt while sending, the decline is retried at the next check.

## The client does not show the server

- Check the path in the client configuration: it must point to `OutlookMcp.exe`, not to the Manager.
- After moving the portable folder, register the client again.
- Look at the status on the page **MCP clients**, see [Outlook MCP Manager](manager.md#mcp-clients).

### OpenCode: entry on both levels

> ““outlook” is under “mcp” and under “mcp” → “servers” – keep one”

**Cause:** `opencode.json` has the entry `outlook` twice: directly under `mcp` (OpenCode 1.x) and under `mcp` →
`servers` (OpenCode 2.x). The OpenCode side shows “check”.

**Action:** keep the level of your OpenCode version (`opencode --version`) and delete the other entry, or **Copy
prompt** and paste it into OpenCode.

### Copilot CLI not found

> “Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.”

**Cause:** the command `copilot` is not on the search path (`PATH`).

**Action:** **Write to config** writes the entry without the CLI; or **Copy command** and run it in a terminal where
`copilot` works.

### Claude Code not found

> “Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.”

**Cause:** the command `claude` is not on the search path (`PATH`).

**Action:** **Copy command** and run it in a terminal where `claude` works.

### File faulty

**Cause:** the configuration file of the client is not valid JSON. The yellow box on the side names the line.

**Action:** correct the file, or restore a backup (`<file>.outlook-mcp-backup-<time>` next to it). The Manager does not
write into a faulty file.

## The Manager does not start

- Look in the technical log `%LOCALAPPDATA%\OutlookMcpData\logs\`.
- Only one Manager runs per user. A second start just ends; use the existing tray icon.

## SmartScreen blocks the setup

The certificate is self-signed. Choose **More info → Run anyway**, or use the portable zip.

## Reporting a problem

Open an issue on GitHub with the Manager version (first line of the technical log after a start) and the relevant lines of the technical log. Do not
paste mail content, addresses or other personal data. Vulnerabilities: see `SECURITY.md`.
