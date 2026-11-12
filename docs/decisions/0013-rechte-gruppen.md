# 0013 – Rechte nach Gruppen, Prüfstelle, delete_safe

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation 5: drei Stufen pro Tool. Die UI-Vorlage (Screen 4) zeigt Gruppen mit einzelnen Ausnahmen.

## Entscheidung
- Gespeichert wird je Gruppe (Mail lesen/ändern/senden/löschen, Kalender lesen/ändern/senden/löschen) mit optionaler Stufe je Tool. Wirksam: Tool-Stufe, sonst Gruppen-Stufe, sonst Vorgabe der Spezifikation.
- «Nur lesen» sperrt jedes ändernde Tool, auch wenn es einzeln erlaubt ist.
- `calendar_update` liegt in «Kalender ändern» (erlaubt), fragt aber nach, sobald andere Teilnehmer betroffen sind.
- Ausnahmen «für diese Sitzung» gelten pro Tool, nur im Speicher; sie heben keine Sperre auf.
- **Eine Prüfstelle** (`ToolGate`) für jeden Aufruf: Recht → Freigabe → Ausführung → Protokoll. Jedes Tool ist ein `GatedTool`; es gibt keinen anderen Weg zu einem Store. Unbekannte Elemente scheitern mit `NOT_FOUND`, bevor gefragt wird.
- **`delete_safe`** (Owner-Entscheidung): löscht nur Termine ohne andere Teilnehmer; sonst `INVALID_ARGUMENT` mit Verweis auf `cancel`/`decline`.

## Alternativen
- Nur pro Tool speichern: die Vorlage zeigt Gruppen.
- Nur Gruppen: die Spezifikation verlangt Stufen pro Tool.
- Freigabe in jedem Tool selbst: Gefahr, dass ein Tool sie vergisst.
