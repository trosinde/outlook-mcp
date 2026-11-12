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

- **Reihenfolge:** erst alles in der PST, die Testkategorie ganz zuletzt; entfernt wird sie über ihre id und danach nachgeprüft. Bleibt etwas übrig, scheitert der Test laut.
- **Verweigert Outlook schreibende Zugriffe** (Object Model Guard, ohne Abfrage), werden die COM-Vertragstests mit dieser Begründung übersprungen. Die Lesetests gegen das Standardpostfach laufen trotzdem. Auf dem Firmenrechner des Owners ist das seit 2026-11-12 abends der Normalfall.

## Alternativen
Testordner im echten Postfach: gelöschte Testdaten blieben in «Gelöschte Elemente».

## Erfahrung beim Einführen
Drei Testläufe haben die Testkategorie in der echten Liste stehen lassen (Initialisierung scheiterte nach dem Anlegen der Kategorie). Sie wurde jeweils von Hand entfernt. Seitdem wird sie zuletzt angelegt und geprüft entfernt.
