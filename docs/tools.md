# Tools

Stand Meilenstein 2: die 8 lesenden Tools. Namen nach Spezifikation Abschnitt 4 (R12). Die ändernden Tools folgen in Meilenstein 3.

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
| `DENIED_BY_POLICY`, `DENIED_BY_USER` | ab Meilenstein 3 (Rechte und Freigaben). |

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
