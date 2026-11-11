# 0005 – Versionierung mit MinVer

- Status: angenommen (2026-11-11)

## Entscheidung

- **MinVer 8** leitet die Version aus dem Git-Tag ab (`v2.0.0` → `2.0.0`). Ohne Tag: `0.0.0-alpha.0.<Commits>`.
- Begründung für das zusätzliche Paket: Abschnitt 8 verlangt «Version aus Git-Tag»; MinVer erledigt das ohne Skript und ohne Laufzeitabhängigkeit (`PrivateAssets=all`).
- CI checkt mit `fetch-depth: 0` aus, damit die Tags sichtbar sind.
- `OutlookMcp.exe --version` gibt die Version aus (ohne Commit-Hash).
