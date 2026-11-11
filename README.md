# Outlook MCP Server v2

Outlook (klassisch, COM) als MCP-Server für Claude Code, Claude Desktop, OpenCode und VS Code – als Windows-Tray-Programm, ohne Admin-Rechte. .NET 10, WPF.

- Spezifikation: [`docs/spec.md`](docs/spec.md)
- UI-Vorlage: [`docs/ui/`](docs/ui/)
- Architektur: [`docs/architecture.md`](docs/architecture.md)
- Entscheidungen: [`docs/decisions/`](docs/decisions/)
- OpenSpec: [`openspec/`](openspec/) – Specs und ein Change pro Meilenstein

## Status

Meilenstein 1 (Gerüst): Der Server antwortet über stdio, hat aber noch keine Tools.

## Bauen

```powershell
dotnet build OutlookMcp.slnx -c Release
dotnet test --solution OutlookMcp.slnx -c Release --filter-not-trait "Category=Outlook"
```

## Ausprobieren

```powershell
dotnet publish src/OutlookMcp.Server -c Release -r win-x64 --self-contained -o publish/app
dotnet publish src/OutlookMcp.Manager -c Release -r win-x64 --self-contained -o publish/app
claude mcp add --scope user outlook -- "$PWD\publish\app\OutlookMcp.exe" --stdio
```
