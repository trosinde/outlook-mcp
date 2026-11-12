# 0006 – Microsoft-Pakete auf der Linie 10.0.x

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
`Microsoft.Extensions.Hosting` (und später `Microsoft.Data.Sqlite`) bleiben auf 10.0.x (aktuell 10.0.15), passend zu .NET 10 LTS (R2). Das MCP-SDK 2.4.0 verlangt selbst nur 10.0.14.

## Alternativen
11.0.0 ist neuer, gehört aber zu .NET 11 (STS) und brächte Laufzeitpakete einer anderen Linie in eine LTS-Anwendung.
