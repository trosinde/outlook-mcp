<!-- Quelle: https://claude.ai/artifact/ScMNFcYpcK3xncHtR9NWV9 (Stand rev 35, 2026-11-11). Diese Datei ist die verbindliche Kopie im Repo. -->

# Spezifikation – Outlook MCP Server v2 (.NET 10, WPF, Tray)

2026-11-11 · Thorsten Rosin

## 1. Auftrag und Ziel

Claude Code baut den Outlook MCP Server neu: als Windows-Tray-Programm mit WPF-Oberfläche auf .NET 10, installierbar und lauffähig ohne Admin-Rechte. Es ist eine saubere Neuimplementierung in einem neuen Repo: Aus dem alten Server wird kein Code kopiert oder portiert. Funktional deckt die neue Version die 23 Tools des alten Servers ab. Neu dazu kommen Rechteverwaltung, Freigaben und ein sauberes Deployment.

**Ausgangslage (Repo `mcp_outlook`, nicht Teil des Auftrags)**

Claude Code bekommt keinen Zugriff auf den alten Code. Massgeblich ist allein diese Spezifikation.

**Zielbild:** Gleicher Stack und gleiches Bedienkonzept wie der neue AzDO MCP Manager ([UI-Proposal](https://claude.ai/artifact/71c6fb60-d3fe-437f-9a58-db755dcbb0fc)), damit beide Tools gleich aussehen und später zusammengeführt werden können.

## 2. Rahmenbedingungen

Alle Punkte sind Muss-Vorgaben. Eine Abweichung braucht vorher meine Zustimmung.

| # | Vorgabe | Konsequenz für die Umsetzung |
|---|---|---|
| R1 | Nur Windows 10/11 x64 | Kein Linux-Build. Zielplattform `net10.0-windows`, RID `win-x64` |
| R2 | .NET 10 LTS | .NET 8 ist seit 10.11.2026 ohne Support. C# 14, Nullable an, Warnungen als Fehler |
| R3 | Oberfläche in WPF, Windows-11-Stil | Eingebautes Fluent-Theme von WPF. Kein Webserver für die UI |
| R4 | Tray-Icon als Einstieg | Fenster schliessen = in den Tray. Der Server läuft weiter |
| R5 | Keine Admin-Rechte für Installation und Betrieb | Nur Benutzerprofil und `HKCU`. Kein Dienst, kein EventLog, kein `HKLM`, kein `Program Files` |
| R6 | Nur klassisches Outlook (COM) | Das «neue Outlook» hat kein COM. Der Server meldet das klar statt still zu scheitern |
| R7 | MCP über stdio | Funktioniert mit Claude Code, Claude Desktop, OpenCode, VS Code |
| R8 | Offizielles MCP C# SDK | NuGet `ModelContextProtocol`, aktuelle stabile Version. Kein eigenes JSON-RPC mehr |
| R9 | Outlook-Interop ohne GAC-Pfade | NuGet-Interop-Paket oder late binding. Build muss auf jedem Rechner laufen |
| R10 | Daten bleiben lokal | Keine Telemetrie, keine Cloud-Dienste. Mailinhalte nicht ins Log |
| R11 | Entwicklung auch unter WSL/Linux möglich | Core und Tests kompilieren mit `EnableWindowsTargeting=true`. COM- und UI-Tests nur unter Windows |
| R12 | Bestehende Tool-Namen bleiben | `outlook_mail_*` und `outlook_calendar_*` unverändert, damit vorhandene Prompts weiter funktionieren |

## 3. Architektur

> **Geändert am 2026-11-11** gemäss Entscheidung [0001](decisions/0001-stdio-und-named-pipe.md) (Modell des AzDO MCP Manager v2). Die ursprüngliche Fassung sah eine Brücke vor, die alles 1:1 an den Manager weiterreicht.

Jeder MCP-Client startet seinen eigenen Serverprozess `OutlookMcp.exe --stdio`. Dieser Prozess erledigt die Tool-Aufrufe selbst, auch den COM-Zugriff auf Outlook. Über eine Named Pipe meldet er sich beim Manager (Tray-App), schickt Protokoll-Ereignisse und holt Freigaben ein. So gibt es ein zentrales Protokoll und Freigaben per Toast, und Lese-Tools funktionieren auch ohne Manager.

```mermaid
flowchart LR
  CC[Claude Code] -- stdio --> S1[OutlookMcp.exe --stdio]
  OC[OpenCode] -- stdio --> S2[OutlookMcp.exe --stdio]
  S1 -- COM, eigener STA-Thread --> OL[Klassisches Outlook]
  S2 -- COM --> OL
  S1 -- "Named Pipe OutlookMcp-&lt;SID&gt;<br/>CurrentUserOnly" --> M
  S2 -- Named Pipe --> M
  subgraph M[OutlookMcpManager.exe · Tray, WPF]
    UI[Fenster & Tray] --- APR[Freigaben]
    APR --- AUD[(Protokoll audit.db)]
  end
  S1 -. liest .-> CFG[(settings.json)]
  M -. schreibt .-> CFG
```

**Prozesse**

- `OutlookMcp.exe` (Konsole): wird vom MCP-Client mit `--stdio` als Unterprozess gestartet. JSON-RPC 2.0, eine Nachricht pro Zeile; auf stdout stehen nur MCP-Nachrichten, Diagnosen gehen nach stderr oder ins Log. Schliesst der Client stdin, beendet sich der Prozess sauber. Jeder Client hat seinen eigenen Prozess.
- `OutlookMcpManager.exe` (WPF, ohne Konsole): Tray, Fenster, Freigaben, Protokoll. Höchstens eine Instanz pro Benutzer (Mutex).
- Verbindung über die Named Pipe `OutlookMcp-<User-SID>` mit `PipeOptions.CurrentUserOnly`. Nachrichten als JSON-Zeilen: `hello`, `event`, `approval_request`, `approval_response`, `approval_cancel`.
- Der Server verbindet sich erst bei Bedarf. Läuft der Manager nicht, startet der Server ihn einmal und wartet höchstens 15 s. Bleibt er unerreichbar, funktionieren lesende Tools weiter; Tools auf «Nachfragen» werden abgelehnt (fail closed). Details: [0002](decisions/0002-verhalten-ohne-manager.md).
- Server und Manager lesen dieselbe `settings.json`. Änderungen erkennt der Server und schickt `notifications/tools/list_changed`.
- Protokollversionen: 2024-11-05 bis 2025-11-25 (mit `initialize`) und 2026-07-28 (ohne Handshake, wie aktuelle Claude-Code-Versionen).

**Outlook-Anbindung**

- Alle COM-Aufrufe laufen auf einem eigenen STA-Thread mit Message-Pump (Dispatcher). Kein COM-Aufruf aus Thread-Pool-Threads.
- Verbindung mit `new Outlook.Application()`: Das hängt sich an die laufende Outlook-Instanz. `Marshal.GetActiveObject` gibt es in .NET 10 nicht.
- COM-Objekte werden konsequent freigegeben. Schleifen über `Items` holen nur die benötigten Felder (`Restrict`/`Find`, kein Volllesen grosser Ordner).
- Ist Outlook nicht offen, zu oder das «neue Outlook», kommt ein klarer Fehlercode an den Client und ein Hinweis im Tray.
- Outlook-Sicherheitsdialoge (Object Model Guard) werden erkannt und als eigener Fehler gemeldet, nicht als Timeout.

**Solution-Aufbau** (siehe [0003](decisions/0003-projektstruktur.md))

| Projekt | Ziel | Inhalt |
|---|---|---|
| `OutlookMcp.Core` | `net10.0` | MCP-Hosting, Tool-Definitionen, Policies, Modelle, Pipe-Nachrichten, Markdown ↔ HTML. Keine Windows-Abhängigkeit |
| `OutlookMcp.Outlook` | `net10.0-windows` | COM-Adapter hinter `IMailStore` / `ICalendarStore`, STA-Dispatcher |
| `OutlookMcp.Server` | `net10.0-windows` (Konsole, `OutlookMcp.exe`) | stdio-Server, Pipe-Client, Start des Managers |
| `OutlookMcp.Manager` | `net10.0-windows` (WPF, `OutlookMcpManager.exe`) | Tray, Fenster, Pipe-Server, Freigaben, Protokoll |
| `OutlookMcp.Tests` | `net10.0` | Unit-Tests gegen einen Fake-Outlook-Adapter |
| `OutlookMcp.IntegrationTests` | `net10.0-windows` | Prozesstests der EXE; Tests gegen echtes Outlook nur lokal unter Windows |

Bibliotheken: `ModelContextProtocol`, `Microsoft.Extensions.Hosting`, `Markdig`, `ReverseMarkdown`, `Serilog` (Datei), `H.NotifyIcon.Wpf` für das Tray-Icon, `CommunityToolkit.Mvvm`. Weitere Pakete nur mit Begründung im PR.

## 4. Funktionsumfang

Version 1 liefert diese 24 Tools mit diesen Namen. Über Parameter, wo nicht unten vorgegeben, entscheidet Claude Code und dokumentiert es in `docs/tools.md`.

| Tool | Wirkung | Standard-Recht |
|---|---|---|
| `outlook_mail_list_accounts` | lesen | erlaubt |
| `outlook_mail_list` | lesen | erlaubt |
| `outlook_mail_list_categories` | lesen | erlaubt |
| `outlook_mail_get` | lesen | erlaubt |
| `outlook_mail_create_draft` | Entwurf | erlaubt |
| `outlook_mail_set_category` | ändern | erlaubt |
| `outlook_mail_set_followup` | ändern | erlaubt |
| `outlook_mail_clear_followup` | ändern | erlaubt |
| `outlook_mail_send` | senden | nachfragen |
| `outlook_mail_reply` | senden | nachfragen |
| `outlook_mail_delete` | löschen | nachfragen |
| `outlook_calendar_list` | lesen | erlaubt |
| `outlook_calendar_get` | lesen | erlaubt |
| `outlook_calendar_check_availability` | lesen | erlaubt |
| `outlook_calendar_suggest_alternative` | lesen | erlaubt |
| `outlook_calendar_create` | eigener Termin | erlaubt |
| `outlook_calendar_create_draft_meeting` | Entwurf | erlaubt |
| `outlook_calendar_set_category` | ändern | erlaubt |
| `outlook_calendar_update` | ändern | nachfragen, wenn Teilnehmer betroffen sind |
| `outlook_calendar_create_meeting` | senden | nachfragen |
| `outlook_calendar_cancel` | senden | nachfragen |
| `outlook_calendar_decline` | senden | nachfragen |
| `outlook_calendar_delete` | löschen | nachfragen |
| `outlook_calendar_delete_safe` | löschen | nachfragen |

**Kategorien (neu gegenüber dem alten Server)**

Zweck: Ein Agent zeigt die Kategorien an, der Nutzer wählt eine, und der Agent holt die neuesten Mails dieser Kategorie aus dem Posteingang, um dafür Antwortentwürfe zu erstellen.

- `outlook_mail_list_categories` liefert die Kategorien der Hauptkategorienliste des Kontos (`Store.Categories`).
  - Parameter: `account` (optional, Standard: Standardkonto), `include_counts` (optional, Standard `false`).
  - Rückgabe je Kategorie: `name`, `color`, `shortcut_key` (falls gesetzt). Mit `include_counts=true` zusätzlich die Anzahl der Mails mit dieser Kategorie im Posteingang.
- `outlook_mail_list` bekommt den Filter `category` (exakter Name, Gross-/Kleinschreibung egal). Gefiltert wird in Outlook per `Restrict` auf `[Categories]`, nicht nachträglich im Server.
  - Mit `folder=inbox`, `limit=5` und Sortierung nach Empfangsdatum absteigend liefert das «die neuesten 5 Mails dieser Kategorie».
  - Jeder Treffer enthält seine Kategorien sowie EntryID und StoreID für Folge-Aufrufe.
- `outlook_mail_create_draft` kann als Antwort auf eine bestehende Mail anlegen (Parameter `reply_to_entry_id`): Empfänger, «AW:»-Betreff und Verlauf kommen aus der Originalmail. Gesendet wird nichts.

**Fachliche Vorgaben für alle Tools**

- Datumswerte als ISO 8601 mit Zeitzone. Ohne Zeitzone gilt die lokale Zeit des Rechners, und die Antwort nennt sie.
- Text für Mail und Termin kommt als Markdown und wird als HTML gespeichert. Beim Lesen wird HTML zu Markdown.
- Listen sind begrenzt (Standard 50, Maximum 500) und melden, ob es weitere Treffer gibt.
- Mehrere Konten werden unterstützt. Der Absender beim Senden ist wählbar, aber nur aus den eigenen Konten.
- Antworten enthalten die Outlook-EntryID und die StoreID, damit Folge-Aufrufe eindeutig sind.
- Fehler kommen als MCP-Fehler mit festem Code (z. B. `OUTLOOK_NOT_RUNNING`, `NEW_OUTLOOK_UNSUPPORTED`, `NOT_FOUND`, `DENIED_BY_POLICY`, `DENIED_BY_USER`, `SECURITY_PROMPT`).

## 5. Rechte und Freigaben

Die KI darf nur lesen, Entwürfe anlegen und markieren, ohne zu fragen. Alles, was eine Mail verschickt, andere Personen benachrichtigt oder etwas löscht, braucht standardmässig meine Freigabe.

- Pro Tool gibt es drei Stufen: **erlaubt**, **nachfragen**, **gesperrt**. Die Vorgaben stehen in der Tabelle in Abschnitt 4. Ich kann sie im Fenster ändern.
- Ein Schalter **Nur lesen** sperrt mit einem Klick alle ändernden Tools, auch im Tray-Menü.
- Freigabe per Windows-Toast und Dialog. Der Dialog zeigt Tool, Client, Konto, Empfänger, Betreff und den Anfang des Textes. Er bietet **Freigeben**, **Ablehnen** und **Im Fenster ansehen**.
- Ohne Antwort nach 120 s gilt die Anfrage als abgelehnt (`DENIED_BY_USER`). Der Wert ist einstellbar.
- Pro Tool kann ich «für diese Sitzung immer erlauben» wählen. Das gilt bis zum Neustart des Managers, nie dauerhaft.
- Konten-Filter: Ich lege fest, welche Postfächer und Kalender die KI überhaupt sieht. Freigegebene Postfächer anderer Personen sind standardmässig ausgeblendet.
- Jeder Aufruf landet im Protokoll: Zeit, Client, Tool, Parameter ohne Mailtext, Ergebnis, Freigabe ja/nein und von wem.
- Gesperrte Tools erscheinen gar nicht erst in der Tool-Liste für den Client. Änderungen an den Rechten melden die Clients über `notifications/tools/list_changed`.

## 6. Tray und WPF-Oberfläche

Die gesamte Konfiguration läuft über ein WPF-Fenster, das man über das Tray-Icon öffnet: per Doppelklick oder über das Menü «Einstellungen öffnen». Eine Konfigurationsdatei von Hand zu bearbeiten ist nie nötig.

Aufbau, Farben und Navigation folgen dem [AzDO-MCP-Manager-Proposal](https://claude.ai/artifact/71c6fb60-d3fe-437f-9a58-db755dcbb0fc): Windows-11-Fenster, Navigation links, Status oben. Die Seiten «Verbindungen & PATs» werden hier zu «Konten».

**Verbindliche UI-Vorlage:** [Outlook MCP Manager – UI-Proposal](https://claude.ai/artifact/8196XXjEWe5UGdDEyyFxtT) mit 8 Screens: Übersicht, Konten, MCP-Clients, Tools & Rechte, Protokoll, Einstellungen, Tray-Menü, Freigabe-Dialog mit Toast. Aufbau, Beschriftungen und Bedienelemente der WPF-Fenster folgen dieser Vorlage. Die Daten darin sind Platzhalter. Abweichungen nur nach Rückfrage.

| Seite | Inhalt |
|---|---|
| Übersicht | Status von Server und Outlook, Kennzahlen (Aufrufe heute, Fehler 24 h, offene Freigaben), aktive Clients, Hinweise (z. B. «neues Outlook erkannt») |
| Konten | Erkannte Postfächer und Kalender, je ein Schalter «sichtbar für KI», Standard-Absender, Verbindungstest |
| MCP-Clients | Fertige Konfiguration für Claude Code, Claude Desktop, OpenCode, VS Code. Knopf «eintragen» schreibt in die Benutzer-Konfiguration des Clients, vorher mit Sicherungskopie |
| Tools & Rechte | Liste aller Tools mit Stufe erlaubt / nachfragen / gesperrt, Schalter «Nur lesen», Freigabe-Timeout |
| Protokoll | Filterbare Liste aller Aufrufe, Detailansicht, Export als CSV |
| Einstellungen | Mit Windows starten, Aufbewahrung des Protokolls (Standard 30 Tage), Log-Level, Sprache DE/EN, Version und Update |

**Tray-Menü:** Status-Zeile, Einstellungen öffnen (direkt auf die gewünschte Seite: Konten, Tools & Rechte, MCP-Clients), Nur lesen an/aus, offene Freigaben, Protokoll, Neu starten, Beenden. Doppelklick öffnet das Fenster. Das Icon zeigt den Zustand: grün = bereit, gelb = Freigabe offen, rot = Outlook nicht erreichbar.

**Technik:** MVVM mit `CommunityToolkit.Mvvm`, eingebautes Fluent-Theme, Hell/Dunkel nach Windows-Einstellung, alle Texte aus Ressourcen (DE und EN), bedienbar per Tastatur, keine Logik im Code-Behind.

## 7. Konfiguration, Secrets, Logging

Alles liegt im Benutzerprofil. Es gibt keine Passwörter oder Tokens in Dateien.

| Was | Ort | Hinweis |
|---|---|---|
| Einstellungen und Rechte | `%APPDATA%\OutlookMcp\settings.json` | Versioniertes Schema, Migration beim Start, Schreiben atomar |
| Protokoll (Aufrufe) | `%LOCALAPPDATA%\OutlookMcp\audit.db` | SQLite, Aufbewahrung einstellbar |
| Technisches Log | `%LOCALAPPDATA%\OutlookMcp\logs\` | Serilog, täglich rollierend, 14 Dateien |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` | Nur wenn in den Einstellungen gewählt |

- Outlook nutzt das angemeldete Windows-Profil. Der Server braucht dafür kein Secret.
- Falls später doch ein Secret nötig wird (z. B. für einen LLM-Agenten), wird es mit DPAPI (`CurrentUser`) verschlüsselt gespeichert, nie im Klartext und nie in `.env`.
- Im Log stehen keine Mailtexte, Betreffs oder Empfänger. Ausnahme ist Log-Level `Debug`, das sich nach 24 h selbst zurücksetzt.
- Kein Windows-EventLog: Eine eigene Event-Quelle anzulegen braucht Admin-Rechte.

## 8. Build und Deployment

Ausgeliefert wird ein Installer pro Benutzer, der ohne Admin-Rechte nach `%LOCALAPPDATA%` installiert und sich unter «Apps» sauber deinstallieren lässt. Daneben gibt es eine ZIP-Variante zum Entpacken und Starten.

- **Build:** `dotnet publish` self-contained, `win-x64`, Release. Auf dem Zielrechner muss keine .NET-Runtime installiert sein.
- **Installer:** Velopack (Installation pro Benutzer, Updates aus einem Ordner oder Feed). Keine MSI, keine MSIX, kein PowerShell-Skript, das der Benutzer ausführen muss.
- **ZIP:** in einen beliebigen Ordner entpacken und `OutlookMcpManager.exe` starten, ohne Installation. Einstellungen und Protokoll liegen trotzdem im Benutzerprofil. «Eintragen» bei den MCP-Clients und der Autostart nutzen den tatsächlichen Ordner der EXE, nicht den Installer-Pfad. Wird der Ordner verschoben, meldet das die Übersicht und bietet an, die Clients neu einzutragen. Updates gibt es hier nur von Hand (neues ZIP drüber entpacken). Entfernen = Autostart aus, Ordner löschen.
- **Erststart:** Der Manager erkennt Outlook, legt die Einstellungen an und bietet auf der Seite MCP-Clients an, Claude Code einzutragen.
- **Deinstallation:** entfernt Programm und Autostart-Eintrag. Einstellungen und Protokoll bleiben, ausser ich wähle «alles entfernen».
- **Signatur:** Keine Signatur in Version 1. Der Build soll das Signieren später per Schalter ermöglichen. Ohne Signatur zeigt Windows SmartScreen eine Warnung (siehe Abschnitt 10).
- **CI:** GitHub Actions (`.github/workflows/build.yml`) auf einem Windows-Runner: Build, Tests, Publish. Ergebnis jedes Laufs sind zwei Artefakte: der Velopack-Installer (`OutlookMcp-Setup.exe`) und das ZIP mit der direkt startbaren EXE. Bei einem Git-Tag landen beide zusätzlich als GitHub-Release.
- **Versionen:** SemVer, Version aus Git-Tag, `CHANGELOG.md` gepflegt.

## 9. Tests und Abnahme

Ich nehme ab, wenn alle Punkte unten auf einem Standard-Firmenrechner ohne Admin-Rechte erfüllt sind.

**Tests**

- Unit-Tests für Core, Policies, Markdown ↔ HTML und jedes Tool gegen den Fake-Adapter. Abdeckung Core mindestens 80 %.
- Integrationstests gegen echtes Outlook mit einem Testordner und Testkalender. Sie räumen nach sich auf.
- MCP-Konformität mit dem MCP Inspector: Initialisierung, `tools/list`, Aufruf jedes Tools, Fehlerfälle.

**Abnahmekriterien**

- Installation und Start ohne Admin-Rechte, auch bei gesperrter PowerShell-Ausführung
- Claude Code findet nach «eintragen» alle erlaubten Tools und ruft sie erfolgreich auf
- Zwei Clients gleichzeitig (Claude Code und OpenCode) ohne Fehler
- `outlook_mail_send` löst eine Freigabe aus. Ablehnen und Timeout liefern `DENIED_BY_USER`, und es geht keine Mail raus
- «Nur lesen» blendet alle ändernden Tools beim Client aus
- Outlook geschlossen → klarer Fehler. Outlook wieder offen → es geht ohne Neustart weiter
- «Neues Outlook» aktiv → Hinweis im Fenster und Fehler `NEW_OUTLOOK_UNSUPPORTED`
- `outlook_mail_list` mit 50 Treffern in einem Postfach mit 50 000 Mails in unter 3 s
- Kein Mailinhalt im technischen Log bei Log-Level `Information`
- Deinstallation hinterlässt keinen Autostart-Eintrag und keine laufenden Prozesse
- Build, Tests und Installer laufen in der Pipeline ohne manuelle Schritte

## 10. Nicht im Umfang und offene Entscheidungen

**Nicht in Version 1**

- E-Mail-Triage-Agent und Urlaubskonflikt-Agent. Sie kommen später als eigene Seiten im Manager und nutzen dann dieselbe Outlook-Anbindung.
- «Neues Outlook» und Microsoft Graph als zweite Anbindung. Die Schnittstellen `IMailStore` / `ICalendarStore` sind aber so geschnitten, dass das später geht.
- Linux und macOS.
- MCP über HTTP. stdio reicht für alle geplanten Clients.
- Kontakte, Aufgaben, Anhänge speichern.

**Vor dem Start zu klären**

| Frage | Vorschlag |
|---|---|
| Velopack oder nur ZIP? | Entschieden: Velopack, ZIP zusätzlich |
| Gibt es ein Code-Signing-Zertifikat von MT? | Entschieden: unsigniert, SmartScreen-Warnung wird akzeptiert. Falls der Installer blockiert wird, die ZIP-Variante nutzen |
| Später ein gemeinsamer Manager für Outlook und AzDO? | Ja, deshalb gleiche Projektstruktur und gleiche UI-Bausteine |
| Neues Repo wo? | Entschieden: GitHub, Repo https://github.com/trosinde/outlook-mcp.git (Zugriff per SSH-Deploy-Key). Name `outlook-mcp` |

**Vor dem Start zu erledigen**

Nichts mehr offen.

## 11. Arbeitsweise für Claude Code

Claude Code arbeitet in fünf Meilensteinen. Nach jedem Meilenstein gibt es einen Pull Request, den ich prüfe, bevor der nächste beginnt.

1. **Gerüst:** Solution, Projekte, `Directory.Build.props`, Analyzer, CI-Pipeline, `CLAUDE.md`, `docs/architecture.md`. Ein leerer MCP-Server antwortet über stdio.
1. **Core und Lese-Tools:** Fake-Adapter, COM-Adapter mit STA-Dispatcher, alle lesenden Tools mit Tests.
1. **Schreib-Tools und Rechte:** restliche Tools, Policies, Freigabe-Dialog, Protokoll.
1. **Oberfläche:** Tray und alle Seiten aus Abschnitt 6, Client-Konfiguration eintragen.
1. **Auslieferung:** Velopack-Installer, ZIP, Signatur-Vorbereitung, Abnahmetests aus Abschnitt 9.

**Regeln**

- Nur nach dieser Spezifikation bauen. Kein Zugriff auf alten Code.
- Keine API und kein Pfad, die Admin-Rechte brauchen. Im Zweifel nachfragen.
- Erst den Test, dann die Umsetzung, für alles in `Core`.
- Kleine Commits mit klarer Nachricht. Kein Commit von Secrets, `bin/`, `obj/`.
- Entscheidungen, die diese Spezifikation offen lässt, kurz in `docs/decisions/` festhalten (eine Datei pro Entscheidung).
- Abweichungen von Abschnitt 2 nur nach Rückfrage.

**Startauftrag zum Einfügen in Claude Code**

```
Du entwickelst den Outlook MCP Server v2 als saubere Neuimplementierung.

Repo: https://github.com/trosinde/outlook-mcp.git
Zugriff ausschliesslich per SSH-Deploy-Key über den Alias github-outlook-mcp (Schritt 0).
Ist es leer, initialisiere es (main). Gearbeitet wird auf Feature-Branches, gemergt nur per Pull Request.

Schritt 0 – Zugang einrichten (vor allem anderen):
1. Erzeuge einen Deploy Key nur für dieses Repo:
   ssh-keygen -t ed25519 -C "claude-code outlook-mcp" -f ~/.ssh/outlook-mcp_deploy -N ""
   Gibt es die Datei schon, nimm die vorhandene und erzeuge keine neue.
2. Ergänze ~/.ssh/config (vorher Sicherungskopie anlegen) um:
   Host github-outlook-mcp
     HostName github.com
     User git
     IdentityFile ~/.ssh/outlook-mcp_deploy
     IdentitiesOnly yes
3. Ist gh angemeldet, trage den Schlüssel selbst ein:
   gh repo deploy-key add ~/.ssh/outlook-mcp_deploy.pub --repo trosinde/outlook-mcp --title claude-code --allow-write
   Sonst zeig mir den Inhalt von ~/.ssh/outlook-mcp_deploy.pub und warte, bis ich ihn unter
   Settings › Deploy keys mit «Allow write access» eingetragen habe.
4. Prüfe mit: ssh -T git@github-outlook-mcp
5. Klone über den Alias: git clone git@github-outlook-mcp:trosinde/outlook-mcp.git
Den privaten Schlüssel nie ausgeben, nie committen, nie kopieren.

Verbindliche Vorgaben, lies beide vollständig, bevor du planst:
1. Spezifikation: docs/spec.md
   («Spezifikation – Outlook MCP Server v2 (.NET 10, WPF, Tray)»)
2. UI-Vorlage: docs/ui/
   («Outlook MCP Manager – UI-Proposal», 8 Screens: Übersicht, Konten, MCP-Clients,
   Tools & Rechte, Protokoll, Einstellungen, Tray-Menü, Freigabe-Dialog mit Toast)

Regeln:
- Baue nur nach Spezifikation und UI-Vorlage. Es gibt keinen Altcode als Vorlage.
- Die Rahmenbedingungen in Abschnitt 2 sind Pflicht. Abweichungen nur nach Rückfrage.
- Die WPF-Fenster folgen der UI-Vorlage in Aufbau, Beschriftungen und Bedienelementen.
  Namen und Zahlen darin sind Platzhalter.
- Lässt die Spezifikation etwas offen, entscheide selbst und halte es in
  docs/decisions/NNNN-<titel>.md fest.
- Keine Secrets, kein bin/, obj/ oder publish/ im Repo.

Ablauf:
1. Lies docs/spec.md und docs/ui/. Fasse in höchstens 15 Punkten zusammen, was du
   verstanden hast, und liste deine offenen Fragen.
2. Plane Meilenstein 1 aus Abschnitt 11: Solution-Struktur, Projekte, NuGet-Pakete mit
   Versionen, GitHub-Actions-Workflow. Warte auf mein OK.
3. Setze Meilenstein 1 auf einem Branch um, öffne einen Pull Request und stoppe.
4. Meilensteine 2 bis 5 laufen gleich: Plan, mein OK, Umsetzung, Pull Request, Stopp.

Jeder Pull Request beschreibt, was gebaut wurde, welche Abnahmekriterien aus Abschnitt 9
erfüllt sind, wie ich es lokal teste und was offen ist.
```
