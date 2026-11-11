# 0003 – Projektstruktur und Namen

- Status: angenommen (2026-11-11)

## Entscheidung

| Projekt | Ziel | Ausgabe | Inhalt |
|---|---|---|---|
| `OutlookMcp.Core` | `net10.0` | Bibliothek | MCP-Hosting (Identität, Capabilities, Client-Erkennung), Pipe-Nachrichten, Einstellungen. Keine Windows-Abhängigkeit |
| `OutlookMcp.Outlook` | `net10.0-windows` | Bibliothek | COM-Adapter hinter `IMailStore`/`ICalendarStore`, STA-Dispatcher (ab M2) |
| `OutlookMcp.Server` | `net10.0-windows` | `OutlookMcp.exe` | stdio-Server, Pipe-Client, Manager-Start |
| `OutlookMcp.Manager` | `net10.0-windows` WPF | `OutlookMcpManager.exe` | Tray, Fenster, Pipe-Server, Freigaben, Protokoll |
| `OutlookMcp.Tests` | `net10.0` | Tests | Unit-Tests, MCP-Ablauf über In-Memory-Pipes |
| `OutlookMcp.IntegrationTests` | `net10.0-windows` | Tests | startet die echte `OutlookMcp.exe`; `Category=Outlook` nur lokal |

- `OutlookMcp.Stdio` heisst `OutlookMcp.Server`, weil es nach 0001 keine Brücke mehr ist, sondern der Server.
- Das MCP-Hosting liegt in Core, damit der komplette MCP-Ablauf unter WSL/Linux testbar ist (R11). Die EXE ergänzt nur den stdio-Transport.
- `IMailStore`/`ICalendarStore` werden in M2 zusammen mit dem Fake-Adapter definiert, nicht als leere Schnittstellen in M1.
- Lösungsdatei im neuen Format `OutlookMcp.slnx`. Paketversionen zentral in `Directory.Packages.props`.
