# 0008 – MCP-SDK und Protokollversionen

- Status: angenommen (2026-11-11)

## Entscheidung

- Offizielles SDK `ModelContextProtocol` 2.4.0 (R8). Die Protokollverhandlung übernimmt das SDK.
- Die Version wird nicht auf 2025-11-25 begrenzt, weil aktuelle Claude-Code-Versionen 2026-07-28 verwenden (siehe 0001, Befund). Getestet werden 2024-11-05, 2025-03-26, 2025-06-18, 2025-11-25 und 2026-07-28.
- Der Server meldet `tools.listChanged = true`, weil sich die Tool-Liste mit Rechten und «Nur lesen» ändert.
- `Microsoft.Extensions.Hosting` bewusst in der .NET-10-Linie (10.0.15), nicht 11.0.0, passend zu R2.
