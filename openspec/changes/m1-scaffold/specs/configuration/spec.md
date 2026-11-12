## ADDED Requirements

### Requirement: Registry is the truth for autostart

Whether autostart is on SHALL be read from the HKCU Run entry itself and SHALL NOT be stored anywhere else. Autostart SHALL count as on only if the entry starts this very OutlookMcpManager.exe; an entry for another folder SHALL be replaced when the user switches autostart on.

#### Scenario: Folder moved
- **WHEN** the Run entry points to OutlookMcpManager.exe in a folder that is no longer used
- **THEN** autostart shows as off, and switching it on rewrites the entry to the current folder

### Requirement: Autostart starts into the tray

The autostart entry SHALL start the manager with the switch --autostart; the manager SHALL then run in the tray without opening a window.

#### Scenario: Windows sign-in
- **WHEN** the user signs in to Windows with autostart on
- **THEN** the manager runs in the tray and no window opens
