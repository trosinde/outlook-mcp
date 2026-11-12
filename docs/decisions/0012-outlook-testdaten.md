# 0012 – Testdaten für die Outlook-Integrationstests

Datum: 2026-11-12 · Status: angenommen

## Kontext
Spezifikation 9: Integrationstests mit Testordner und Testkalender, die nach sich aufräumen.

## Entscheidung
- Die COM-Vertragstests legen eine **temporäre PST** an (`AddStoreEx`), füllen sie mit den Daten aus `ContractData` und entfernen sie danach (`RemoveStore`). Das Postfach des Benutzers bekommt keine Testmails, und nichts landet in «Gelöschte Elemente».
- **Ausnahme Kategorie:** Für PST-Dateien führt Outlook die Hauptkategorienliste im Standardpostfach. Die Testkategorie «MCP Test Rot» steht deshalb während der Tests in der echten Liste und wird danach immer entfernt, auch wenn das Anlegen scheitert.
- Testmails sind ungesendete Mails mit gesetzter Empfangszeit; Termine liegen im Januar 2099.
- Weitere Prüfungen gegen das echte Standardpostfach lesen nur (50 Mails unter 3 s, Kalender der nächsten Woche).
- Nur lokal mit laufendem klassischem Outlook: `dotnet test --filter-trait "Category=Outlook"`. Fragt Outlook nach Zugriff, «Zugriff gewähren für 10 Minuten» wählen.

## Alternativen
Testordner im echten Postfach: gelöschte Testdaten blieben in «Gelöschte Elemente».

## Erfahrung beim Einführen
Zwei frühe Testläufe haben die Testkategorie in der echten Liste stehen lassen (Initialisierung scheiterte, xUnit räumte nicht auf). Sie wurde von Hand entfernt; seitdem räumt die Fixture auch bei Fehlern auf.
