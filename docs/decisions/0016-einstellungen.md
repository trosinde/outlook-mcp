# 0016 – settings.json

Datum: 2026-11-12 · Status: angenommen

## Entscheidung
- `%APPDATA%\OutlookMcp\settings.json`, `schema_version` 1, snake_case. Inhalt: `rights` (`groups`, `tools`), `read_only`, `approval_timeout_seconds` (10–3600, Standard 120), `accounts` (Sichtbarkeit je Konto-id für `mail`/`calendar`), `adapter`, `audit_retention_days`, `log_level`, `debug_until`.
- Beim ersten Start mit Standardwerten angelegt. Ältere Dateien werden migriert, unbekannte Schlüssel bleiben erhalten (`JsonExtensionData`).
- Schreiben atomar: Temp-Datei im selben Ordner, dann `File.Replace`.
- Unlesbare Datei → umbenannt nach `settings.json.broken-<Zeit>`, Standardwerte, Hinweis im Tray-Menü.
- Bearbeitet wird sie über den Manager (M3: «Nur lesen» im Tray; M4: alle Seiten), nie von Hand nötig.
- Log-Stufe Debug setzt `debug_until` = jetzt + 24 h und springt danach auf Information (Regel in Core).
