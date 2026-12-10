# Settings, data and privacy

## Folders

| What | Where |
|---|---|
| Program (setup) | `%LOCALAPPDATA%\OutlookMcp\` – replaced on update, deleted on uninstall |
| Settings | `%APPDATA%\OutlookMcp\settings.json` |
| Audit log | `%LOCALAPPDATA%\OutlookMcpData\audit.db` |
| Technical log | `%LOCALAPPDATA%\OutlookMcpData\logs\manager-YYYYMMDD.log`, the last 14 files |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `OutlookMcpManager` |

Version 0.2.0-rc.1 kept audit log and technical log in `%LOCALAPPDATA%\OutlookMcp`. The Manager moves them to
`%LOCALAPPDATA%\OutlookMcpData` once on its first start; existing data there is never overwritten.

## settings.json

The Manager creates the file on its first start. Everything in it can be set in the [main window](manager.md#main-window);
there is no need to edit the file. If you do, exit the Manager first; the changes apply on the next start. Unknown keys are kept. If the file is damaged, the Manager starts with defaults, keeps the damaged file as
`settings.json.broken-<time>` and says so in the tray menu.

| Key | Default | Meaning |
|---|---|---|
| `read_only` | `false` | Same as **Read only** in the tray menu |
| `approval_timeout_seconds` | `120` | How long an approval waits (10 to 3600) |
| `audit_retention_days` | `30` | Audit entries older than this are deleted |
| `log_level` | `information` | `information`, `warning` or `debug`. Debug falls back to information after 24 hours. |
| `rights.groups` | see [Tools](tools.md) | Level per group (page **Tools & permissions**) |
| `rights.tools` | – | Level per tool, overriding its group: `allowed`, `ask` or `blocked` |
| `accounts` | – | Visibility per account id: `{ "mail": false, "calendar": true }` (page **Accounts**) |
| `default_account` | – | Account id used when a tool gets no account; otherwise Outlook's default account |
| `vacation_decline` | mode `off` | The vacation helper, see [Vacation decline](vacation-decline.md) |

Example: never offer sending, always ask before creating appointments:

```json
{
  "rights": {
    "tools": {
      "outlook_mail_send": "blocked",
      "outlook_calendar_create": "ask"
    }
  }
}
```

The default level of each group is listed in [Tools](tools.md).

## Audit log

Every tool call is recorded: time, client, tool, parameters, result or error code, and who approved it. **Mail and
appointment texts are not stored**, and recipient lists are reduced to their count. Other parameters (for example a
subject or a search term) are stored. Entries are deleted after `audit_retention_days`. The vacation helper writes
its actions there too, without the decline text; what it handled is kept in the same database until the
retention has passed after the invitation's start.

## Technical log

For troubleshooting. It never contains mail content, subjects or recipients, except at log level `debug`, which ends
by itself after 24 hours.

## Privacy

- The server talks only to the local Outlook and to the MCP clients on your computer. No telemetry, no cloud service.
- What a tool returns goes to your MCP client and from there to its AI provider. Use **Read only**, **Blocked** tools
  and hidden accounts to limit what the AI can see and do.
- Shared mailboxes of other people are hidden from the AI.
