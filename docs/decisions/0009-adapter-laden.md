# 0009 – Adapter laden und Fake-Adapter

Datum: 2026-11-12 · Status: angenommen (Fake-Projekt vom Owner freigegeben)

## Kontext
Spezifikation 3: Core und Manager referenzieren keinen Adapter direkt; der Adapter wird beim Start per DI gewählt.

## Entscheidung
- Jede Adapter-DLL enthält genau eine Klasse, die `IOutlookAdapterFactory` aus Core umsetzt.
- Der Manager lädt `OutlookMcp.<Name>.dll` aus seinem eigenen Ordner. Erlaubte Namen stehen fest in `AdapterSelection` (`com`, `fake`); andere Werte fallen auf `com` zurück. So lädt eine Einstellung nie fremden Code.
- Auswahl: Umgebungsvariable `OUTLOOKMCP_ADAPTER`, ab M3 zusätzlich settings.json. Standard `com`. In der Oberfläche ausgeblendet.
- Die Manager-Projektdatei verweist nur für die Build-Reihenfolge auf die Adapter (`ReferenceOutputAssembly=false`).
- `OutlookMcp.Fake` ist ein eigenes Projekt (Abweichung von der Projekttabelle, vom Owner freigegeben). Er dient Unit-Tests und den CI-Prozesstests und wird nicht ausgeliefert.

## Alternativen
- Direkter Projektverweis: verboten durch die Spezifikation.
- Alle DLLs eines Plugin-Ordners laden: lädt unbekannten Code.
- Fake nur im Testprojekt: CI-Prozesstests hätten keine Tools.
