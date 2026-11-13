# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [SemVer](https://semver.org/lang/de/). Die Version kommt aus dem Git-Tag.

## [Unreleased]

### Added
- Meilenstein 3 (Schreib-Tools und Rechte): die 16 ändernden Tools (Entwürfe auch als Antwort, Kategorien, Kennzeichnung, Senden, Antworten, Löschen; Termine, Besprechungen, Ändern, Absagen, Ablehnen, Löschen, `delete_safe`).
- Rechte je Gruppe mit Ausnahmen je Tool, «Nur lesen», Freigabe per Dialog und Windows-Toast (120 s), «Für diese Sitzung immer erlauben».
- Protokoll aller Aufrufe in `audit.db` (ohne Mailtext), Aufbewahrung 30 Tage.
- `settings.json` mit Versionierung, Migration, atomarem Schreiben.
- Tray: gelbes Icon bei offener Freigabe, «Nur lesen», «Offene Freigaben».
- Markdown → HTML ohne rohes HTML; Log-Stufe Debug endet nach 24 h.

### Fixed
- Einzelne Projekte bauten ohne Solution nach `artifacts\app\` statt `artifacts\app\<Konfiguration>\`.
- Meilenstein 2 (Core und Lese-Tools): `outlook_mail_list_accounts`, `outlook_mail_list` (mit Filter `category`), `outlook_mail_list_categories`, `outlook_mail_get`, `outlook_calendar_list`, `outlook_calendar_get`, `outlook_calendar_check_availability`, `outlook_calendar_suggest_alternative`. Parameter in `docs/tools.md`.
- Austauschbare Outlook-Anbindung: Schnittstellen in Core, COM-Adapter (late binding, eigener STA-Thread, Wachhund für Sicherheitsdialoge), Fake-Adapter, gemeinsame Vertragstests.
- Der Manager lädt den Adapter zur Laufzeit nach Namen (`OUTLOOKMCP_ADAPTER`, Standard `com`).
- Pipeline: COM-Adapter im ZIP, Abdeckungsschwelle 80 % für Core.
- Meilenstein 1 (Gerüst): Solution mit sechs Projekten, zentrale Build-Einstellungen, OpenSpec mit übertragener Spezifikation.
- `OutlookMcp.exe` leitet stdio an den Manager weiter und startet ihn bei Bedarf (max. 15 s).
- `OutlookMcpManager.exe` mit Tray-Icon, einer Instanz pro Benutzer, Pipe nur für den eigenen Benutzer, leerem MCP-Server und Datei-Log.
- Tray-Menü «Mit Windows starten» (HKCU\…\Run) und «Beenden».
- GitHub Actions: Build, Tests mit Abdeckung, self-contained ZIP; Linux-Job für Core.
