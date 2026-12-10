## Decisions

### D1 Menu window instead of the context menu
The system context menu (H.NotifyIcon ContextMenu with the Fluent theme) cannot show coloured labels and showed no
check marks. Like the SonarQube MCP Manager, a borderless top-most window opens at the cursor on left or right click
and closes on Escape, on losing focus and after each choice. The tray icon itself stays H.NotifyIcon.

### D2 Colours
Fixed status colours as in the SonarQube MCP Manager (green #107C10, yellow #E3B100, red #C42B1C) with light tints
as label backgrounds; text and surfaces from the Fluent theme, so light and dark both work. Colour never stands
alone: every dot has a word next to it.

### D3 Progress
`IProgress<VacationProgress>` reported synchronously by the scanner and the runner; the service keeps the latest
value and tells the UI at most every 100 ms, on a new phase and at the end of a phase. Reading has no total (the
calendar is paged), so the bar is indeterminate there.

### D4 Check now in mode Off
Scans and shows periods and invitations, records nothing as handled and writes no audit entry – the owner can try
his rules before choosing a mode.
