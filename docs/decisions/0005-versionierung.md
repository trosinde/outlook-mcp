# 0005 – Version aus dem Git-Tag

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- Die Pipeline setzt `-p:Version=<Tag ohne v>`; ohne Tag `0.0.0-ci.<Laufnummer>`. Lokal gilt `0.0.0-dev`.
- Kein Zusatzpaket. Der Commit-Hash steht automatisch in der InformationalVersion (`+<sha>`), die der Server als `serverInfo.version` meldet.

## Alternativen
MinVer oder Nerdbank.GitVersioning: komfortabler, aber ein zusätzliches Paket für eine Zeile in der Pipeline.
