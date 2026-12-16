# 0024 – Löschen eigener Termine ohne Teilnehmer, Anhänge speichern

Datum: 2026-12-16 · Status: angenommen (Change `mail-conversation-attachments`, Owner-Freigabe 2026-12-16)

## Kontext
Die Tagesplanung legt Fokus-Blöcke im Kalender an, verschiebt und löscht sie ohne Rückfrage. «Kalender löschen» steht
nach Spezifikation 4 auf «Nachfragen». Die Gruppe ganz zu erlauben würde auch `outlook_calendar_delete` freigeben, das
jeden Termin entfernt, auch Besprechungen mit anderen Teilnehmern. Der Owner: «Löschen im Manager generell erlauben,
finde ich ein heisses Eisen. Wenn dann Löschen eigener Termine ohne Teilnehmer.»

Dazu braucht die Tagesplanung die Anhänge der Mails als Dateien und als Text.

## Entscheidung
- Kein neuer Code und keine neue Gruppe für das Löschen. Der Owner setzt für `outlook_calendar_delete_safe` die
  Stufe «Erlaubt» als Ausnahme pro Tool. «Kalender löschen» und `outlook_calendar_delete` bleiben auf «Nachfragen».
- `delete_safe` verweigert wie bisher (Entscheidung 0013) jede Besprechung mit anderen Teilnehmern, auch mit nur einem
  Raum oder einem optionalen Teilnehmer, und jede Einladung von jemand anderem. Tests decken beide Fälle ab.
- `outlook_mail_save_attachments` liegt in «Mail lesen», weil es in Outlook nichts ändert; «Nur lesen» sperrt es nicht.
  Weil es Dateien schreibt, steht es von Anfang an auf «Nachfragen» (Ausnahme pro Tool in neuen und migrierten
  Einstellungen, Schema 3). Es schreibt nur in Ordner der Liste «Allowed attachment folders»; die Liste ist leer.

## Alternativen
- Gruppe «Kalender löschen» erlauben: vom Owner abgelehnt, gibt auch das Löschen fremder Besprechungen frei.
- Neue Gruppe nur für `delete_safe`: nicht nötig, die Ausnahme pro Tool leistet dasselbe; die UI-Vorlage hat acht
  Gruppen.
- Anhänge in «Mail ändern»: falsche Bedeutung und durch «Nur lesen» gesperrt.
- Anhänge fest unter `%LOCALAPPDATA%\OutlookMcpData\attachments`: einfacher, aber die Tagesplanung braucht die Dateien
  neben ihren Aufgabenordnern.
