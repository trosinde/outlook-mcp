# Outlook MCP Server – Konzept

> Zusammenfassung für Leser:innen ohne Code-Einblick. Verbindlich sind die Specs unter `openspec/specs/` und die
> Entscheidungen unter `docs/decisions/`; bei Widerspruch gelten diese.

2026-12-10 · Thorsten Rosin

## Ziel und Abgrenzung

Der Server gibt KI-Assistenten (Claude Code, Claude Desktop, OpenCode, VS Code mit GitHub Copilot) kontrollierten
Zugriff auf das **klassische Outlook auf dem eigenen Rechner**: Mails, Kategorien und Kalender. Alles läuft lokal,
ohne Cloud-Dienst, ohne Admin-Rechte und ohne Telemetrie.

- **Zweck:** Mails und Termine abfragen statt suchen, Entwürfe und Antworten vorbereiten, freie Zeiten finden.
- **Grundsatz:** Nichts wird gesendet, gelöscht oder abgesagt, was die Nutzerin oder der Nutzer nicht erlaubt hat.
- **Basis:** Stack, Pipelines, Release, Doku und Vorgehen wie bei den MCP-Servern für AzDO, SonarQube und Polarion.
- **Nicht unterstützt:** das neue Outlook (`olk.exe`). Es hat keine Programmierschnittstelle; der Manager erkennt es
  und sagt, was zu tun ist.

## Aufbau

| Teil | Aufgabe |
|---|---|
| `OutlookMcp.exe` (Bridge) | Wird von jedem MCP-Client gestartet, reicht stdio 1:1 an den Manager weiter, startet ihn bei Bedarf. Keine eigene Logik. |
| `OutlookMcpManager.exe` (Manager) | Läuft einmal pro Benutzer im Tray. Hält die einzige Outlook-Verbindung, prüft Rechte, fragt nach Freigaben, schreibt das Protokoll, enthält das Hauptfenster und die Ferien-Absage. |
| Adapter | Austauschbare Outlook-Anbindung: COM für das klassische Outlook, ein Fake für Tests. Der Manager lädt ihn zur Laufzeit. |

Bridge und Manager sprechen über eine Named Pipe, die nur der eigene Benutzer öffnen kann. Alle Clients teilen sich
denselben Manager und dieselben Einstellungen.

## Werkzeuge für die KI

24 Tools in acht Gruppen. Die Namen bleiben stabil, damit bestehende Prompts weiter funktionieren.

| Gruppe | Beispiele | Standard |
|---|---|---|
| Mail lesen | Konten, Mails nach Ordner/Kategorie/Absender/Datum, Kategorien mit Anzahl, einzelne Mail | Erlaubt |
| Mail ändern | Entwurf, Kategorie, Nachverfolgung setzen/entfernen | Erlaubt |
| Mail senden | Senden, Antworten | Nachfragen |
| Mail löschen | Löschen | Nachfragen |
| Kalender lesen | Termine, Termin, frei/belegt anderer, Vorschlag für freien Termin | Erlaubt |
| Kalender ändern | eigener Termin, Besprechungsentwurf, Kategorie, Ändern | Erlaubt |
| Kalender senden | Besprechung senden, Absagen, Ablehnen | Nachfragen |
| Kalender löschen | Löschen | Nachfragen |

Ändern eines Termins fragt immer nach, sobald andere Teilnehmende betroffen sind. Die vollständige Liste steht im
Handbuch, Kapitel Tools.

## Rechte und Freigaben

- Jede Gruppe und jedes einzelne Tool steht auf **Erlaubt**, **Nachfragen** oder **Gesperrt**. Gesperrte Tools sehen
  die Clients gar nicht.
- **Nur lesen** sperrt mit einem Klick alles, was etwas ändert.
- **Nachfragen** zeigt einen Dialog und eine Windows-Benachrichtigung: welcher Client, welches Tool, Absender,
  Empfänger, Betreff und der Anfang des Texts. «View in window» zeigt den ganzen Text. Ohne Antwort ist die Anfrage
  nach 120 Sekunden abgelehnt (einstellbar 10–3600 s).
- «Für diese Sitzung immer erlauben» gilt bis zum Neustart des Managers und wird nie gespeichert.
- Konten lassen sich für Mail und Kalender einzeln ausblenden; geteilte Postfächer anderer sind standardmässig
  ausgeblendet. Ein Standard-Absender gilt für Tools ohne Kontoangabe.

## Manager-Fenster

Ein Fenster mit Navigation links, wie bei den anderen MCP-Servern (Entscheidung 0022). Es gibt keinen
Einrichtungsassistenten: beim ersten Start öffnet sich die Seite MCP clients mit einem Willkommensbanner.

| Seite | Inhalt |
|---|---|
| Overview | Zustand von Outlook und Server, verbundene Clients, Aufrufe heute, Fehler in 24 h, offene Freigaben, Hinweise mit Aktion |
| Accounts | Sichtbarkeit pro Postfach für Mail und Kalender, Standard-Absender, Verbindungstest |
| MCP clients | Eine Karte pro Werkzeug (Claude, GitHub Copilot, OpenCode) mit Umschalter CLI/Desktop: Eintragen per Klick mit Sicherungskopie oder per Prompt; OpenCode in WSL nur zum Kopieren |
| Tools & permissions | Stufe pro Gruppe und Tool, Nur lesen, Timeout, Ausnahmen der Sitzung |
| Log | Alle Aufrufe mit Filter, Details und CSV-Export |
| Vacation decline | Ferien-Absage |
| Settings | Autostart, Aufbewahrung, Log-Stufe, Version und Update, Ordner |

Das Tray-Menü zeigt den Zustand farbig (grün bereit, gelb Freigabe offen, rot Outlook nicht nutzbar) und führt direkt
auf die wichtigsten Seiten.

## Ferien-Absage

Ein Hintergrundhelfer im Manager (Entscheidung 0021). Er erkennt die eigenen Ferien an Regeln (Kategorie, z. B.
«Ferien», oder ein Tag wie `#ferien`) und lehnt Einladungen anderer in dieser Zeit mit einem eigenen Text ab. Modi:
Aus, Nur melden, Nachfragen (Text im Pop-up änderbar) und Automatisch. Eigene Termine werden nie angefasst. «Check now»
zeigt Fortschritt und Ergebnis.

## Daten und Datenschutz

| Was | Wo |
|---|---|
| Einstellungen | `%APPDATA%\OutlookMcp\settings.json` |
| Protokoll (SQLite) | `%LOCALAPPDATA%\OutlookMcpData\audit.db`, Aufbewahrung 30 Tage (einstellbar) |
| Technisches Log | `%LOCALAPPDATA%\OutlookMcpData\logs\`, 14 Dateien |

- Das Protokoll enthält Zeit, Client, Tool, Parameter ohne Mailtext, Ergebnis und wer freigegeben hat.
- Das technische Log enthält keine Mailtexte, Betreffs oder Empfänger. Ausnahme: Log-Stufe Debug, die sich nach
  24 Stunden selbst zurückstellt.
- Keine Geheimnisse in Dateien, keine Telemetrie, kein Windows-Ereignisprotokoll.

## Installation und Betrieb

- Setup pro Benutzer ohne Admin-Rechte (Velopack) oder portables ZIP. Releases sind signiert und mit
  SHA-256-Prüfsummen; das Handbuch liegt als PDF bei.
- Updates prüft die installierte Version beim Start und alle 6 Stunden auf GitHub; installiert wird nur auf Klick.
- Autostart nur, wenn gewählt (Eintrag unter `HKCU\…\Run`). Deinstallation entfernt Programm und Autostart;
  Einstellungen und Protokoll bleiben.

## Vorgehen

Jede Änderung beginnt als OpenSpec-Change (`openspec/changes/`), Code erst nach Freigabe durch den Owner, dann
Feature-Branch und Pull Request. `main` ist geschützt; Build, Tests und OpenSpec-Prüfung müssen grün sein. Offene
Punkte werden als Entscheidung unter `docs/decisions/` festgehalten.
