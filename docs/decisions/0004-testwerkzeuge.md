# 0004 – Testwerkzeuge

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- xUnit v3 (4.0.3) auf der Microsoft Testing Platform (`global.json` → `test.runner`). xUnit 4 unterstützt unter dem .NET-10-SDK kein VSTest mehr.
- Abdeckung mit `Microsoft.Testing.Extensions.CodeCoverage`, Ausgabe Cobertura. Damit entfallen `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` und `coverlet.collector`.
- Keine Assertion-Bibliothek; `Assert` von xUnit genügt.
- Kategorien: `Process` (echte EXEs, Registry-Testschlüssel) läuft in CI; `Outlook` (echtes Outlook, ab M2) nur lokal.
- Prozesstests laufen nacheinander in einer Collection und als eigene Instanz (`OUTLOOKMCP_INSTANCE`).
- Die 80-%-Schwelle für Core wird ab M2 in der Pipeline erzwungen; in M1 wird nur gemessen.

## Alternativen
VSTest mit coverlet: mit xUnit 4 und .NET 10 nicht mehr lauffähig.
