# 0017 – Markdown → HTML, Termintexte

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- Markdig mit Tabellen, Aufzählungs-Extras, Aufgabenlisten, Autolinks und weichen Umbrüchen als Zeilenumbruch. **Rohes HTML ist abgeschaltet:** Was die KI als HTML schreibt, erscheint als sichtbarer Text. So lässt sich nichts verstecken (`display:none`) oder einschleusen.
- **Termintexte:** Outlooks Termin hat kein `HTMLBody`, nur `Body` (Text) oder RTF. Markdown wird deshalb für Termine zu reinem Text umgewandelt. Abweichung von «wird als HTML gespeichert» (Spezifikation 4) für Termine, technisch bedingt.

## Alternativen
- HTML durchreichen: Risiko versteckter Inhalte.
- Termin-HTML über den Word-Editor des Inspektors: braucht eine Outlook-Oberfläche, nicht im Hintergrund möglich.
