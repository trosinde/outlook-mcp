# 0008 – COM über late binding

Datum: 2026-11-12 · Status: angenommen

## Kontext
R9: Outlook-Interop ohne GAC-Pfade, per NuGet-Interop-Paket oder late binding. Der Build muss auf jedem Rechner laufen.

## Entscheidung
Der COM-Adapter spricht Outlook über `dynamic` an (late binding), wie das Projekt mailclassifier. Kein Interop-Paket. Konstanten (Ordnertypen, Farben, HRESULTs) stehen kommentiert im Adapter.

## Alternativen
`Microsoft.Office.Interop.Outlook` aus NuGet: veraltetes PIA für .NET Framework, bindet an eine Office-Version und bringt keine Typsicherheit, die die Vertragstests nicht ohnehin prüfen.

## Folgen
Tippfehler in Eigenschaftsnamen fallen erst zur Laufzeit auf. Die Vertragstests gegen echtes Outlook (Kategorie `Outlook`) decken jeden Zugriff ab.
