# Design: m2-read-tools

## Decisions

| # | Decision | Alternatives considered | File |
|---|---|---|---|
| D1 | COM via late binding (`dynamic`), no interop package | NuGet `Microsoft.Office.Interop.Outlook` (old, .NET Framework PIA) | `docs/decisions/0008-com-late-binding.md` |
| D2 | Manager loads `OutlookMcp.<Adapter>.dll` from its own folder by a fixed name list; selection `OUTLOOKMCP_ADAPTER`, later settings | direct project reference (forbidden by spec 3); plugin folder scan (loads unknown code) | `0009-adapter-laden.md` |
| D3 | Server never starts Outlook; process check first (`OUTLOOK` vs. `olk`), then attach | `Activator.CreateInstance` alone (starts Outlook invisibly) | `0010-outlook-verbindung.md` |
| D4 | Tool errors are tool results (`isError`) with `{"error":{"code","message"}}` | JSON-RPC protocol errors (numeric codes, the model often never sees them) | `0011-fehler-als-tool-ergebnis.md` |
| D5 | Watchdog per COM call: security dialog of OUTLOOK.EXE → `SECURITY_PROMPT`; no answer in 30 s → `OUTLOOK_BUSY` | plain timeout (spec forbids reporting prompts as timeout) | `0010-outlook-verbindung.md` |
| D6 | Fake adapter as own project, not shipped | fake only inside the test project (no tools in CI process tests) | `0009-adapter-laden.md` |
| D7 | Integration tests use a temporary PST store as test folder and test calendar | test folder in the real mailbox (deleted items would stay in "Gelöschte Elemente") | `0012-outlook-testdaten.md` |

## Ids

`o1:<StoreID>:<EntryID>` for items, `o1:<StoreID>:<EntryID>:<occurrence start UTC ticks>` for occurrences of a series, `s1:<StoreID>` for accounts. Only the adapter reads them.

## Lists

Mail lists use `Folder.GetTable` with a DASL filter (category, unread, date, subject, sender), only the needed columns and `Sort`; dates in UTC columns. 50 rows of a 50,000-mail folder are read without touching the other items. Calendar lists use `Items` with `IncludeRecurrences` and `Restrict`, because tables do not expand series.

## Risks

- Category matching relies on DASL `Keywords =` (any value, case-insensitive). Covered by contract tests on the PST.
- A security dialog blocks the STA thread until the user answers; later calls report `SECURITY_PROMPT` too.
