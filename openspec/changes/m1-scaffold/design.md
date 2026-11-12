# Design: m1-scaffold

## Context

The owner's spec fixes the process model (bridge + manager), the stack and the constraints of section 2. This change builds the skeleton without any Outlook access. Diagram and details: `docs/architecture.md`.

## Decisions

| # | Decision | Alternatives considered | File |
|---|---|---|---|
| D1 | Code and OpenSpec in English, docs in German, UI DE/EN | everything German (OpenSpec keywords SHALL/MUST read badly) | `docs/decisions/0001-sprache.md` |
| D2 | Bridge copies bytes, no JSON parsing; manager started via shell execute so it does not inherit stdio handles | parse JSON-RPC in the bridge; `UseShellExecute=false` (client would hang on exit) | `0002-bruecke-ohne-protokoll.md` |
| D3 | Pipe name `OutlookMcp.<SID>`, explicit ACL (own SID allow, NETWORK deny), client uses `CurrentUserOnly` | `CurrentUserOnly` only (no network deny); fixed name | `0003-pipe-und-zugriff.md` |
| D4 | xUnit v3 on Microsoft Testing Platform, MS code coverage; categories `Process` (CI) and `Outlook` (local) | VSTest + coverlet (no longer supported by xUnit 4 on .NET 10) | `0004-testwerkzeuge.md` |
| D5 | Version from tag via `-p:Version`, no extra package | MinVer, Nerdbank.GitVersioning | `0005-versionierung.md` |
| D6 | Microsoft.Extensions on 10.0.x, not 11.0 | latest 11.0 (built for .NET 11) | `0006-paketlinie-net10.md` |
| D7 | Autostart via HKCU Run, registry is the only truth, tray toggle from milestone 1 | flag in settings.json; scheduled task | `0007-autostart.md` |

## Risks

- Mixed builds: WSL and Windows SDK in the same clone overwrite each other's `obj/`. Mitigation: documented in CLAUDE.md (one toolchain per clone).
- Two bridges starting at the same moment both start a manager; the second exits on the mutex. Covered by an integration test.
