# 0006 – Sprache in Code, Doku und Oberfläche

- Status: angenommen (2026-11-11)

## Entscheidung

- Code, Bezeichner, Log-Meldungen und Commit-Nachrichten auf Englisch.
- Doku im Repo (`docs/`, PR-Texte) auf Deutsch.
- Oberflächentexte Deutsch (Standard) und Englisch, als WPF-Ressourcenwörterbücher `Resources/Strings.de.xaml` / `Strings.en.xaml` mit `DynamicResource`. Das erlaubt den Sprachwechsel ohne Code-Generator; vollständig ab Meilenstein 4.
- Fehlercodes für Clients bleiben englisch (`OUTLOOK_NOT_RUNNING`, …), wie in der Spezifikation.
