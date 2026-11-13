# 0014 – Freigabe per Dialog und Toast

Datum: 2026-11-12 · Status: angenommen (Toast mit Knöpfen vom Owner gewählt)

## Entscheidung
- Jede Anfrage öffnet den Dialog nach Screen 8 und einen Windows-Toast mit «Freigeben»/«Ablehnen». Beide beantworten dieselbe Anfrage; die erste Antwort gilt und schliesst das andere.
- Ohne Antwort bis `ExpiresAt` (Standard 120 s) → abgelaufen → `DENIED_BY_USER`. Dialog schliessen ohne Antwort = Ablehnen.
- Toast über `Microsoft.Toolkit.Uwp.Notifications` 7.1.3. Dafür zielt der Manager auf `net10.0-windows10.0.17763.0` (Windows 10 1809+, weiter R1).
- Die Bibliothek registriert die EXE beim **ersten Toast** unter HKCU (`Software\Classes\AppUserModelId\<Pfad>` und einen COM-Aktivator unter `Software\Classes\CLSID`). Kein Admin nötig. Jeder Ordner, aus dem der Manager läuft, bekommt eigene Einträge.
- **Für M5:** Die Deinstallation entfernt diese Einträge (`ToastNotificationManagerCompat.Uninstall()` bzw. die Schlüssel des Installationspfads).
- Unterdrückt Windows den Toast («Nicht stören») oder fehlt die Plattform, läuft alles über den Dialog weiter.
- Testschalter `OUTLOOKMCP_TEST_APPROVAL=deny|timeout` wirkt nur in Testinstanzen (`OUTLOOKMCP_INSTANCE` gesetzt) und kann nie freigeben.

## Alternativen
- Nur Hinweis ohne Knöpfe (Tray-Balloon): kein Paket, aber Abweichung von der Vorlage.
- Windows App SDK: viel grösser.
