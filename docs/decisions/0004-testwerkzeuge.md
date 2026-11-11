# 0004 – Testwerkzeuge

- Status: angenommen (2026-11-11)

## Entscheidung

- **xUnit v3** (4.x) auf der **Microsoft.Testing.Platform** (`global.json` → `"test": { "runner": "Microsoft.Testing.Platform" }`). VSTest wird von xUnit v3 4.x mit dem .NET-10-SDK nicht mehr unterstützt.
- **Shouldly** für Assertions. FluentAssertions ist ab Version 8 kostenpflichtig.
- **Microsoft.Testing.Extensions.CodeCoverage** für die Abdeckung (Cobertura). CI bricht ab, wenn `OutlookMcp.Core` unter 80 % fällt.
- Statt `coverlet`, `Microsoft.NET.Test.Sdk` und `xunit.runner.visualstudio` (VSTest) – entfallen.
- Kategorien: `Process` (startet die EXE, ohne Outlook, läuft in CI), `Outlook` (echtes Outlook, nur lokal).
- Telemetrie der Testplattform ist in CI abgeschaltet (`TESTINGPLATFORM_TELEMETRY_OPTOUT=1`), passend zu R10.
