## 1. Core (tests first)

- [x] 1.1 Tests: scan reports progress until every meeting is checked; run reports one step per candidate; Check now in mode Off scans but acts on nothing
- [x] 1.2 `VacationProgress`, `VacationScanPhase`, progress in scanner and runner, `scanWhenOff`

## 2. Manager

- [x] 2.1 `TrayMenuWindow` with coloured dot and labels, ✓ for switches; `TrayIconHost` opens it on click
- [x] 2.2 `TrayViewModel`: status dot, Outlook label, vacation label, progress in the vacation row
- [x] 2.3 `VacationDeclineService.CheckNow`, throttled `Progress`; page progress bar and result line
- [x] 2.4 `tools/Screenshots` renders the new menu

## 3. Docs and close

- [x] 3.1 Manual (Manager, vacation decline), CHANGELOG
- [x] 3.2 CI green; owner checks the menu and Check now on his computer
- [x] 3.3 After the merge: `openspec archive tray-colours-and-check-progress`
