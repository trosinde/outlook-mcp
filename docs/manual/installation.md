# Installation

## Requirements

- Windows 10 (1809 or later) or Windows 11, x64.
- **Classic Outlook** (Microsoft 365 / Outlook 2016 or later) with a configured profile. The new Outlook has no
  programming interface for local programs and is not supported.
- No .NET installation needed: the program brings its own runtime.
- No administrator rights: everything goes into your user profile.

## Download

Every release on [GitHub Releases](https://github.com/trosinde/outlook-mcp/releases) has these files:

| File | Use |
|---|---|
| `OutlookMcp-win-Setup.exe` | Setup per user. Installs into `%LOCALAPPDATA%\OutlookMcp`, creates a Start menu entry, can be updated. |
| `OutlookMcp-<version>-portable.zip` | The same program as a folder. Extract anywhere and start `OutlookMcpManager.exe`. Updates are manual. |
| `OutlookMcp-Manual-<version>.pdf` | This manual. |
| `SHA256SUMS.txt` | Checksums of all files. |

Releases are signed with the certificate `CN=Outlook MCP Manager` (see `SECURITY.md` in the repository for its
thumbprint). It is a self-signed certificate, so Windows SmartScreen may still warn on the first start: choose
**More info → Run anyway**. If the setup is blocked by a company policy, use the portable zip.

Check a download (PowerShell):

```powershell
Get-FileHash .\OutlookMcp-win-Setup.exe -Algorithm SHA256
Get-AuthenticodeSignature .\OutlookMcp-win-Setup.exe
```

The hash must match the line in `SHA256SUMS.txt`.

## Install with the setup

1. Start `OutlookMcp-win-Setup.exe`. It installs without asking for administrator rights and starts the Manager.
2. The tray icon (blue envelope with a green dot) appears in the notification area.
3. Register the server in your MCP client (next section).

## Use the portable zip

1. Extract the zip into a folder of your choice, e.g. `C:\Tools\OutlookMcp`.
2. Start `OutlookMcpManager.exe` once.
3. Register the server in your MCP client with the path of that folder.

If you move the folder later, the overview says so and **Register again** updates the clients. Switch **Start with
Windows** off and on, so it points to the new folder too.

## Register in MCP clients

The client always starts `OutlookMcp.exe`. It starts the Manager by itself if it is not running.

The easy way: open the Manager (tray icon → **Open manager**), page **MCP clients**, and use the card of your tool –
Claude, GitHub Copilot or OpenCode, see [MCP clients](manager.md#mcp-clients). On the first start the window opens
there by itself. The manual way:

**Claude Code** (path of the setup; for the portable zip use your folder):

```
claude mcp add outlook --scope user -- "%LOCALAPPDATA%\OutlookMcp\current\OutlookMcp.exe"
```

**Claude Desktop** and other clients with the key `mcpServers` (VS Code, Copilot CLI and OpenCode use a slightly
different entry: copy it from the page **MCP clients**):

```json
{
  "mcpServers": {
    "outlook": {
      "command": "C:\\Users\\<you>\\AppData\\Local\\OutlookMcp\\current\\OutlookMcp.exe"
    }
  }
}
```

Start classic Outlook, then the client. In Claude Code `/mcp` shows **outlook** with its tools.

## Update

- **Setup:** run the setup of the new version; it updates in place. Settings and audit log stay.
- **Portable zip:** exit the Manager (tray menu **Exit**), replace the folder content with the new zip.

## Uninstall

- **Setup:** Windows **Settings → Apps → Installed apps → Outlook MCP Manager → Uninstall**. This removes the program
  and its autostart entry. Settings (`%APPDATA%\OutlookMcp`) and audit log (`%LOCALAPPDATA%\OutlookMcpData`) stay;
  delete both folders if you want to remove everything.
- **Portable zip:** switch **Start with Windows** off, exit the Manager, delete the folder.
