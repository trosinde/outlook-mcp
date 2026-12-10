# Tools

Stand Meilenstein 3: alle 24 Tools. Namen nach Spezifikation Abschnitt 4 (R12).

## Rechte und Freigaben

Jeder Aufruf läuft durch eine Prüfstelle: Recht → Freigabe → Ausführung → Protokoll (Entscheidung 0013).

| Gruppe | Tools | Standard |
|---|---|---|
| Mail lesen | list_accounts, list, list_categories, get | erlaubt |
| Mail ändern | create_draft, set_category, set_followup, clear_followup | erlaubt |
| Mail senden | send, reply | nachfragen |
| Mail löschen | delete | nachfragen |
| Kalender lesen | list, get, check_availability, suggest_alternative | erlaubt |
| Kalender ändern | create, create_draft_meeting, set_category, update¹ | erlaubt |
| Kalender senden | create_meeting, cancel, decline | nachfragen |
| Kalender löschen | delete, delete_safe | nachfragen |

¹ `update` fragt nach, sobald andere Teilnehmer betroffen sind (eigene Besprechung mit Teilnehmern oder Einladung von anderen).

- **erlaubt** läuft sofort; **nachfragen** öffnet Dialog und Toast; ohne Antwort nach 120 s (einstellbar) `DENIED_BY_USER`; **gesperrt** wird gar nicht angeboten.
- «Nur lesen» sperrt alle ändernden Tools; Clients bekommen `notifications/tools/list_changed`.
- «Für diese Sitzung immer erlauben» gilt pro Tool bis zum Neustart des Managers.
- Texte kommen als Markdown. Mails werden als HTML gespeichert; rohes HTML in der Eingabe wird nicht übernommen. Termintexte speichert Outlook ohne HTML: sie werden als reiner Text gespeichert (Entscheidung 0017).

## Gemeinsame Regeln

| Thema | Regel |
|---|---|
| Datum (Eingabe) | ISO 8601. Mit Zeitzone (`2026-11-12T09:00+01:00`, `…Z`) gilt sie; ohne Zeitzone (`2026-11-12T09:00`, `2026-11-12`) gilt die lokale Zeit des Rechners. Nicht existierende Zeiten (Zeitumstellung) sind `INVALID_ARGUMENT`. |
| Datum (Ausgabe) | Lokale Zeit mit Offset, z. B. `2026-11-12T09:00:00+01:00`. Jede Antwort mit Zeiten nennt `time_zone` (IANA, z. B. `Europe/Berlin`). |
| Listen | `limit` Standard 50, Maximum 500 (grössere Werte werden auf 500 gesetzt), `offset` zum Blättern. `has_more` sagt, ob es weitere Treffer gibt. |
| Texte | Mail- und Terminkörper kommen als Markdown (aus HTML umgewandelt). |
| Konten | `account` = id, Adresse oder Anzeigename aus `outlook_mail_list_accounts`. Ohne Angabe: Standardkonto. Freigegebene Postfächer anderer Personen sind ausgeblendet (Spezifikation 5). |
| ids | Undurchsichtige Zeichenketten. Nur unverändert an andere Tools weitergeben. |
| Namen | JSON-Felder in snake_case. Felder ohne Wert fehlen. |

## Fehler

Ein fehlgeschlagener Aufruf liefert ein Tool-Ergebnis mit `isError: true` und diesem Inhalt (Entscheidung 0011):

```json
{ "error": { "code": "NOT_FOUND", "message": "Mail not found." } }
```

| Code | Bedeutung |
|---|---|
| `OUTLOOK_NOT_RUNNING` | Klassisches Outlook läuft nicht (der Server startet es nie selbst) oder die Verbindung ging verloren. Nach dem Start von Outlook geht es ohne Neustart weiter. |
| `NEW_OUTLOOK_UNSUPPORTED` | Nur das neue Outlook läuft, oder klassisches Outlook ist nicht installiert. |
| `NOT_FOUND` | Element, Ordner oder Konto gibt es nicht oder es ist für die KI ausgeblendet. |
| `INVALID_ARGUMENT` | Parameter fehlt, ist falsch geformt oder ausserhalb des Bereichs. |
| `SECURITY_PROMPT` | Outlook zeigt eine Sicherheitsabfrage oder hat den Zugriff verweigert. |
| `OUTLOOK_BUSY` | Outlook hat nicht innerhalb von 30 s geantwortet (z. B. offener Dialog). |
| `DENIED_BY_POLICY` | Tool ist in den Einstellungen gesperrt. |
| `DENIED_BY_USER` | Freigabe abgelehnt oder ohne Antwort abgelaufen. Es wurde nichts ausgeführt. |

## outlook_mail_list_accounts

Keine Parameter. Antwort: Liste von

| Feld | Inhalt |
|---|---|
| `id` | Konto-id |
| `name` | Anzeigename |
| `email` | SMTP-Adresse, falls bekannt |
| `type` | `exchange`, `data_file` (PST), `shared`, `other` |
| `is_default` | Standardkonto |

## outlook_mail_list

| Parameter | Standard | Bedeutung |
|---|---|---|
| `account` | Standardkonto | |
| `folder` | `inbox` | `inbox`, `sent`, `drafts`, `deleted`, `junk`, `outbox` oder Pfad wie `Inbox/Projekte` (der erste Teil darf ein bekannter Name sein, sonst ab oberstem Ordner) |
| `category` | – | Nur Mails mit dieser Kategorie (exakter Name, Gross/klein egal). Gefiltert in Outlook (Restrict). |
| `unread_only` | `false` | |
| `since`, `until` | – | Empfangen ab / vor |
| `subject_contains` | – | |
| `from` | – | Absendername oder -adresse enthält |
| `sort` | `received_desc` | oder `received_asc` |
| `limit`, `offset` | 50, 0 | |

Antwort: `account`, `folder`, `items[]` (`id`, `subject`, `from{name,address}`, `received`, `is_read`, `categories[]`, `has_attachments`), `has_more`, `time_zone`.

**Die neuesten 5 Mails einer Kategorie:** `category=<Name>`, `folder=inbox`, `limit=5`.

## outlook_mail_get

| Parameter | Standard | Bedeutung |
|---|---|---|
| `id` | – (Pflicht) | aus `outlook_mail_list` |
| `include_body` | `true` | |
| `max_body_chars` | 20000 | längere Körper werden gekürzt, `body_truncated: true` |

Antwort: `id`, `subject`, `from`, `to[]`, `cc[]`, `received`, `is_read`, `categories[]`, `importance` (`low`/`normal`/`high`), `conversation_topic`, `attachments[]` (`name`, `size`), `body` (Markdown), `body_truncated`, `time_zone`.

## outlook_mail_list_categories

| Parameter | Standard | Bedeutung |
|---|---|---|
| `account` | Standardkonto | |
| `include_counts` | `false` | Anzahl Mails je Kategorie im Ordner |
| `folder` | `inbox` | Ordner für Zählung und für Kategorien ausserhalb der Hauptliste |

Antwort: `account`, `folder`, `categories[]` mit `name`, `color` (`red`, `orange`, … `dark_maroon`, `none`), `shortcut_key` (`Ctrl+F2` … `Ctrl+F12`), `in_master_list`, `count` (nur mit `include_counts`). Kategorien, die nur an Mails hängen, erscheinen mit `in_master_list: false`.

## outlook_calendar_list

| Parameter | Standard | Bedeutung |
|---|---|---|
| `account` | Standardkonto | |
| `start` | jetzt | |
| `end` | `start` + 7 Tage | höchstens 366 Tage nach `start` |
| `calendar` | Standardkalender | Pfad eines Kalenderordners |
| `limit`, `offset` | 50, 0 | |

Antwort: `account`, `items[]` (`id`, `subject`, `start`, `end`, `all_day`, `location`, `organizer`, `is_meeting`, `is_recurring`, `busy_status`, `categories[]`), `has_more`, `time_zone`. Jede Wiederholung einer Serie ist ein eigenes Element mit eigener id. `busy_status`: `free`, `tentative`, `busy`, `out_of_office`, `working_elsewhere`.

## outlook_calendar_get

| Parameter | Standard | Bedeutung |
|---|---|---|
| `id` | – (Pflicht) | aus `outlook_calendar_list`, auch für einzelne Wiederholungen |
| `max_body_chars` | 20000 | |

Antwort: `appointment` (wie in der Liste), `attendees[]` (`name`, `address`, `type`: `required`/`optional`/`resource`, `response`: `none`/`organizer`/`tentative`/`accepted`/`declined`/`not_responded`), `body`, `body_truncated`, `time_zone`.

## outlook_calendar_check_availability

| Parameter | Standard | Bedeutung |
|---|---|---|
| `attendees` | – (Pflicht) | 1 bis 20 Adressen |
| `start`, `end` | – (Pflicht) | höchstens 31 Tage |
| `interval_minutes` | 30 | 5 bis 240 |

Antwort: `start`, `end`, `attendees[]` (`attendee`, `resolved`, `free_in_window`, `busy[]` mit `start`, `end`, `status`), `time_zone`. Frei/Gebucht kommt von Exchange; `resolved: false` heisst: Adresse unbekannt oder keine Daten veröffentlicht.

## outlook_calendar_suggest_alternative

| Parameter | Standard | Bedeutung |
|---|---|---|
| `duration_minutes` | – (Pflicht) | 1 bis 1440 |
| `start` | jetzt | |
| `end` | `start` + 7 Tage | höchstens 31 Tage |
| `attendees` | – | weitere Personen (Frei/Gebucht nötig) |
| `max_suggestions` | 5 | 1 bis 20 |
| `workday_start`, `workday_end` | `08:00`, `18:00` | Montag bis Freitag |

Antwort: `duration_minutes`, `attendees[]`, `suggestions[]` (`start`, `end`), `time_zone`. Vorschläge beginnen zur vollen Viertelstunde, überschneiden sich nicht und berücksichtigen den eigenen Kalender sowie die Frei/Gebucht-Zeiten aller Personen. `free` und `working_elsewhere` blockieren nicht, `tentative`, `busy` und `out_of_office` schon. Unbekannte Personen ergeben `NOT_FOUND`.

## outlook_mail_create_draft

| Parameter | Standard | Bedeutung |
|---|---|---|
| `account` | Standardkonto | ignoriert mit `reply_to_id` |
| `to`, `cc`, `bcc` | – | Adressen |
| `subject` | – | ignoriert mit `reply_to_id` |
| `body` | – | Markdown |
| `reply_to_id` | – | Entwurf als Antwort: Empfänger, «AW:»-Betreff und Verlauf aus der Originalmail; `body` steht über dem Verlauf |
| `reply_all` | `false` | mit `reply_to_id`: allen antworten |

Antwort: `id`, `saved: "drafts"`, `reply_to_id`. Gesendet wird nichts.

## outlook_mail_set_category

`id`, `add[]`, `remove[]` (mindestens eins). Antwort: `id`, `categories[]` nach der Änderung.

## outlook_mail_set_followup / outlook_mail_clear_followup

`set_followup`: `id`, `due` = `today`, `tomorrow`, `this_week`, `next_week`, `no_date` (Standard) oder `yyyy-MM-dd`. `clear_followup`: `id`.

## outlook_mail_send (nachfragen)

`to[]` (Pflicht), `subject` (Pflicht), `body` (Markdown), `cc[]`, `bcc[]`, `account` (nur eigene Exchange-Konten; Datendateien und fremde Postfächer → `INVALID_ARGUMENT`). Antwort: `sent: true`, `from`.

## outlook_mail_reply (nachfragen)

`id`, `body` (Markdown, über dem Verlauf), `reply_all` (Standard `false`). Antwort: `sent: true`, `reply_to`.

## outlook_mail_delete (nachfragen)

`id`. Verschiebt nach «Gelöschte Elemente». Antwort: `deleted: true`, `moved_to: "deleted"`.

## outlook_calendar_create

| Parameter | Standard | Bedeutung |
|---|---|---|
| `subject`, `start`, `end` | – (Pflicht) | ISO 8601, `end` nach `start` |
| `all_day` | `false` | |
| `location`, `body` | – | `body` als Markdown, gespeichert als Text |
| `busy_status` | `busy` | `free`, `tentative`, `busy`, `out_of_office`, `working_elsewhere` |
| `categories[]` | – | |
| `reminder_minutes` | Outlook-Standard | 0 bis 40320 |
| `account`, `calendar` | Standardkonto/-kalender | |

Eigener Termin ohne Teilnehmer. Antwort: `id`, `subject`, `start`, `end`, `sent: false`.

## outlook_calendar_create_draft_meeting / outlook_calendar_create_meeting (nachfragen)

Wie `create`, zusätzlich `attendees[]` (Pflicht), `optional_attendees[]`. `create_draft_meeting` speichert ohne Einladungen; `create_meeting` versendet sie (`sent: true`).

## outlook_calendar_set_category

`id`, `add[]`, `remove[]`. Antwort: `id`, `categories[]`.

## outlook_calendar_update (nachfragen, wenn Teilnehmer betroffen)

`id` und mindestens eins von `subject`, `start`, `end`, `location`, `body`, `busy_status`. Nur `start` verschiebt und behält die Dauer. Nur der Organisator kann eine Besprechung ändern; Teilnehmer bekommen die Aktualisierung. Antwort: `id`, `updated: true`, `attendees_notified`.

## outlook_calendar_cancel (nachfragen)

`id`, `message`. Nur als Organisator: Absage an alle, Besprechung wird entfernt. Sonst `INVALID_ARGUMENT` mit Hinweis auf `decline`.

## outlook_calendar_decline (nachfragen)

`id`, `message`, `send_response` (Standard `true`). Nur für Einladungen anderer; entfernt den Termin. Sonst `INVALID_ARGUMENT` mit Hinweis auf `cancel`.

## outlook_calendar_delete (nachfragen)

`id`. Löscht ohne Benachrichtigung. Für Besprechungen besser `cancel` oder `decline`.

## outlook_calendar_delete_safe (nachfragen)

`id`. Löscht nur eigene Termine ohne andere Teilnehmer. Bei Besprechungen mit Teilnehmern wird nichts gelöscht: `INVALID_ARGUMENT` mit Hinweis auf `cancel` bzw. `decline` (Owner-Entscheidung 2026-11-12).
