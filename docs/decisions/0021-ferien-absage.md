# 0021 – Ferien-Absage als Hintergrundhelfer im Manager

Datum: 2026-12-10 · Status: angenommen (Change `add-vacation-decline`, Owner-Freigabe 2026-12-10; umgesetzt nach `align-with-mcp-family`)

## Kontext
Der Owner will Einladungen anderer während seiner Ferien automatisch absagen lassen, mit einem höflichen Text, der
sich auf die Einladung bezieht, und will Absagen im Protokoll sehen. Ausserdem soll der Tray zeigen, ob Outlook
installiert, gestartet und erreichbar ist.

## Entscheidung
- Helfer im Manager, keine zweite App: gleiche Outlook-Verbindung, Freigaben und Protokoll.
- Ferien erkennen über Regeln (Kategorie oder Tag in Betreff/Text, optional nur ganztägig/abwesend); Standard:
  Kategorie «Ferien».
- Modi Aus (Standard), Nur melden, Nachfragen, Automatisch; «Nur lesen» schaltet auf Nur melden.
- Beim Nachfragen ist der Absagetext im Pop-up änderbar.
- Absagevorlage mit Platzhaltern; Standardtext deutsch im Wortlaut des Owners, in den Einstellungen änderbar.
  Die Oberfläche bleibt englisch (0018); die Vorlage ist Inhalt, kein Oberflächentext.
- Jede Aktion im Protokoll mit Client «Vacation decline», ohne Absagetext.
- Outlook-Zustand alle 30 s, nur lesend; Tray rot bei jedem Zustand ausser «bereit».

## Alternativen
- Eigene Tray-App: doppelte Outlook-Verbindung, eigene Freigaben und Protokoll.
- Über MCP von einem KI-Client aus: läuft nur, solange ein Client offen ist.

## Nachtrag Umsetzung (2026-12-10)
- Das Hauptfenster (Meilenstein 4) gibt es noch nicht. Die Seite «Vacation decline» ist bis dahin ein eigenes Fenster
  aus dem Tray (`Vacation/VacationDeclineWindow.xaml`) und wird später die Seite zwischen «Log» und «Settings».
- «Recent declines» im Tray öffnet bis zur Protokollseite (M4) dieselbe Seite; sie zeigt die letzten Absagen aus dem
  Protokoll.
- Schliesst der Owner das Pop-up ohne Antwort, gilt das wie ein Timeout (morgen erneut fragen), nicht als «Ablehnen».
- «Nur melden»-Funde werden pro Termin einmal protokolliert, nicht bei jeder Prüfung.
- Prüft nur Konten, die keine Datendatei (PST) sind: aus einer PST kann Outlook keine Antwort senden.
- Fehler, die «Outlook gerade nicht da» bedeuten (nicht gestartet, neues Outlook, Sicherheitsabfrage, beschäftigt),
  brechen den Lauf ab und zählen nicht als Fehlversuch; andere Fehler zählen, nach drei gilt der Termin als erledigt.

## Nachtrag Hauptfenster (2026-12-10, Change `add-main-window`)
- Die Seite ist jetzt eine Seite des Hauptfensters (`Vacation/VacationDeclineView.xaml`); das eigene Fenster entfällt.
- «Recent declines» öffnet die Seite Log, gefiltert auf den Helfer (siehe 0022).
