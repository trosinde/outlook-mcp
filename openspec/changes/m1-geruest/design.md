# Design

## Context

Siehe `proposal.md` – Why. Verbindlich sind `docs/spec.md` (Abschnitt 2, R1–R12) und `docs/ui/`. Die Architektur steht in `docs/architecture.md`.

## Goals / Non-Goals

**Goals:**
- Der riskante Weg Client → stdio → Server → Pipe → Manager läuft schon in M1 durchgängig und ist getestet.
- Die ganze Solution kompiliert unter Linux/WSL; der MCP-Ablauf ist ohne Windows testbar (R11).

**Non-Goals:**
- Tools, COM-Anbindung, Rechte, Freigaben, Protokoll-Datenbank (M2/M3).
- Seiten der UI-Vorlage über die Navigation hinaus (M4), Installer (M5).

## Decisions

- **stdio pro Client, Named Pipe zum Manager, COM im Serverprozess** statt Brücke mit COM nur im Manager. Modell des AzDO MCP Manager v2; Lese-Tools laufen ohne Manager. HTTP mit API-Key und TLS wurde verworfen. → `docs/decisions/0001-stdio-und-named-pipe.md`
- **Ohne Manager:** einmal starten, 15 s warten, danach fail closed für «Nachfragen». → `docs/decisions/0002-verhalten-ohne-manager.md`
- **MCP-Hosting in Core**, `OutlookMcp.Server` statt `OutlookMcp.Stdio`. Damit laufen Handshake-Tests über In-Memory-Pipes auch unter Linux. → `docs/decisions/0003-projektstruktur.md`
- **Client-Erkennung per Message-Filter** aus `initialize` oder `_meta`. Grund: Claude Code 2.1.322 nutzt 2026-07-28 ohne `initialize` und ohne `ping`; ein Hook auf `notifications/initialized` hätte Claude Code nie erkannt. → `docs/decisions/0001` (Befund), `docs/decisions/0008-mcp-sdk-und-protokoll.md`
- **stdout-Schutz:** `Console.Out` → stderr als erste Anweisung, Host ohne Konsolen-Logger, Serilog nur in Datei (`shared`, mehrere Prozesse). Alternative «Logger konfigurieren» reicht nicht, weil jede Bibliothek auf `Console.Out` schreiben könnte.
- **xUnit v3 auf Microsoft.Testing.Platform, Shouldly, MS Code Coverage.** → `docs/decisions/0004-testwerkzeuge.md`
- **MinVer** für die Version aus dem Git-Tag. → `docs/decisions/0005-versionierung.md`
- **Texte als WPF-Ressourcenwörterbücher** (`Strings.de.xaml`/`Strings.en.xaml`) statt resx, weil kein Code-Generator nötig ist und die Sprache zur Laufzeit wechseln kann. → `docs/decisions/0006-sprache.md`
- **UI-Ergänzungen** (Tool-Gruppen aufklappbar, Karte «Claude Code (WSL)», Autostart standardmässig aus). → `docs/decisions/0007-ui-ergaenzungen.md`

## Risks / Trade-offs

- [Manager als Kindprozess des Servers könnte mit einem Prozessbaum beendet werden] → Prüfung in M4; Ausweg Start über Explorer oder ohne Job-Vererbung.
- [Zwei Clients = zwei COM-Verbindungen] → Outlook verträgt mehrere COM-Clients; Messung in M2.
- [Kurzlebige Clients enden, bevor ein kalt gestarteter Manager bereit ist, `hello` geht verloren] → nur Anzeige betroffen; Protokoll schreibt ab M3 der Server notfalls selbst.
- [`ThemeMode` (Fluent) ist in WPF als experimentell markiert (WPF0001)] → Warnung gezielt unterdrückt, R3 verlangt das eingebaute Fluent-Theme.
