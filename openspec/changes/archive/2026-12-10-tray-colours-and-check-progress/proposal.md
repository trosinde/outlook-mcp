## Why

The owner compared the tray menus of Outlook MCP and SonarQube MCP: Outlook shows only grey text and no colours, so
the state of Outlook and of the vacation helper is not visible at a glance, and switches show no check mark. On the
vacation page, **Check now** gives no feedback at all – nothing shows that the calendar is being read, how many
entries match the vacation pattern or that the check has ended. In mode Off it silently does nothing.

## What Changes

- Tray menu as a small window like the SonarQube MCP Manager (instead of the system context menu): title with a
  coloured status dot, row **Classic Outlook** with a coloured state label, row **Vacation decline** with its mode as
  a coloured label and the last check (or the progress while it runs), ✓ for Read only, Vacation decline on and Start
  with Windows, a yellow count for pending approvals.
- Vacation helper reports progress: appointments read and matches of the vacation rules, then invitations checked
  (n of m), then invitations handled (n of m).
- Vacation page: **Check now** shows a progress bar with these counts, is disabled while it runs and ends with a
  result line (counts, actions, or why it did not run). In mode Off it scans and lists, but acts on nothing.

Approved by the owner in the conversation of 2026-12-10 ("angleichen", progress bar for Check now).

## Capabilities

### Modified Capabilities
- `ui`: tray menu shows states in colour.
- `vacation-decline`: Check now gives feedback.

## Impact

- Core: `VacationProgress`, `VacationScanPhase`; optional progress for `VacationScanner.ScanAsync` and
  `VacationDeclineRunner.RunAsync`; `RunAsync(scanWhenOff)`. Tests first.
- Manager: `TrayMenuWindow`, `TrayViewModel` pills, `VacationDeclineService.CheckNow`/`Progress`, page progress.
- No new package.
