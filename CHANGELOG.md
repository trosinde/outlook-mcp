# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [SemVer](https://semver.org/lang/de/). Die Version kommt aus dem Git-Tag.

## [Unreleased]

### Added
- Meilenstein 1 (Gerüst): Solution mit sechs Projekten, zentrale Build-Einstellungen, OpenSpec mit übertragener Spezifikation.
- `OutlookMcp.exe` leitet stdio an den Manager weiter und startet ihn bei Bedarf (max. 15 s).
- `OutlookMcpManager.exe` mit Tray-Icon, einer Instanz pro Benutzer, Pipe nur für den eigenen Benutzer, leerem MCP-Server und Datei-Log.
- Tray-Menü «Mit Windows starten» (HKCU\…\Run) und «Beenden».
- GitHub Actions: Build, Tests mit Abdeckung, self-contained ZIP; Linux-Job für Core.
