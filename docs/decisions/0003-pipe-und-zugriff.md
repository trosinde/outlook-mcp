# 0003 – Pipe-Name und Zugriff

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation Abschnitt 3: eine Named Pipe pro Benutzer, nur der eigene Benutzer darf zugreifen. Der Owner hat am 2026-11-12 klargestellt: kein Mehrbenutzer-Betrieb, das Programm läuft für den, der es startet.

## Entscheidung
- Name `OutlookMcp.<SID>`. Pipe-Namen sind rechnerweit; die SID verhindert Kollisionen, ohne Mehrbenutzer-Funktionen einzuführen.
- Server-ACL: eigene SID Vollzugriff, NETWORK verweigert, keine geerbten Einträge.
- Besitzer der Pipe ist der Standard-Besitzer des eigenen Tokens. Normal ist das der Benutzer; in einem Prozess mit erhöhten Rechten (z. B. GitHub-Runner) ist es BUILTIN\Administratoren. Genau diesen Wert vergleicht `CurrentUserOnly` auf der Client-Seite. Ein fest gesetzter Benutzer als Besitzer liess unter erhöhten Rechten jede Verbindung scheitern (Fehler in PR #3).
- Client mit `PipeOptions.CurrentUserOnly`: Windows prüft, dass die Pipe dem eigenen Benutzer gehört. Ein fremder Prozess kann sich nicht als Manager ausgeben.
- Mutex im Sitzungs-Namensraum `Local\`.

## Alternativen
- Nur `CurrentUserOnly` auf beiden Seiten: schliesst den Netzwerkzugriff desselben Kontos nicht aus.
- Fester Name ohne SID: Kollision, wenn auf einem Terminalserver zwei Personen arbeiten.
