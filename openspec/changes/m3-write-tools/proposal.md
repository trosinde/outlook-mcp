# Proposal: m3-write-tools (Milestone 3 – Schreib-Tools und Rechte)

## Why

Milestone 2 can only read. Milestone 3 completes the 24 tools of spec section 4 and adds what makes them safe to use: rights per tool, approvals by dialog and toast, the read-only switch and the audit log (spec sections 5 and 7).

## What Changes

- The 16 remaining tools: mail `create_draft` (also as reply via `reply_to_id`), `set_category`, `set_followup`, `clear_followup`, `send`, `reply`, `delete`; calendar `create`, `create_draft_meeting`, `set_category`, `update`, `create_meeting`, `cancel`, `decline`, `delete`, `delete_safe`.
- Markdown → HTML for mail and appointment bodies (Markdig, raw HTML in the input is not passed through).
- `settings.json` (versioned, migrated, written atomically): rights per tool group with per-tool overrides (as on the UI template's page «Tools & Rechte»), read-only, approval timeout, account visibility, adapter.
- One gate in Core for every tool call: policy → approval → execution → audit. Blocked tools and, with read-only, all changing tools disappear from `tools/list` (`list_changed`).
- Approval: WPF dialog after UI template screen 8 plus a Windows toast with «Freigeben»/«Ablehnen» (owner decision of 2026-11-12); timeout 120 s → `DENIED_BY_USER`; «Für diese Sitzung immer erlauben» per tool until restart.
- Audit log in SQLite (`audit.db`): time, client, tool, parameters without mail text, result, approval and by whom; retention 30 days, cleaned daily.
- Tray: icon yellow while an approval is open; menu gains «Nur lesen» and «Offene Freigaben (n)».
- Packages: Markdig, Microsoft.Data.Sqlite 10.0.15, Microsoft.Toolkit.Uwp.Notifications 7.1.3 (toast). The manager targets `net10.0-windows10.0.17763.0` for the toast API (still R1: Windows 10/11).

## Out of Scope

- The window with its pages, including editing rights, the audit page and CSV export, the link «Im Fenster ansehen» (milestone 4).
- Language switch and log-level setting in the UI (milestone 4); the log-level Debug auto-reset is implemented here because it belongs to the logging rules.
- Installer (milestone 5).

## Acceptance criteria (spec section 9) this change contributes to

- «outlook_mail_send löst eine Freigabe aus. Ablehnen und Timeout liefern DENIED_BY_USER, und es geht keine Mail raus»
- «"Nur lesen" blendet alle ändernden Tools beim Client aus»
- «outlook_mail_set_category setzt und entfernt Kategorien auf einer Mail, Outlook zeigt die Änderung sofort»
- «Kein Mailinhalt im technischen Log bei Log-Level Information»
- «Claude Code findet nach "eintragen" alle erlaubten Tools und ruft sie erfolgreich auf» (all 24)

## Capabilities

### Modified Capabilities

- `permissions`: groups with per-tool overrides, gate order, toast, client name in the dialog, session exception scope.
- `calendar-tools`: meaning of `delete_safe`.
- `mail-tools`: Markdown safety, follow-up values.
- `audit-logging`: approval sources.
- `configuration`: settings content and unknown values.

## Impact

- Writes to Outlook for the first time. On the owner's machine Outlook currently refuses many programmatic accesses; sending will then show an Outlook prompt or fail with `SECURITY_PROMPT`, even after the approval in our dialog.
- New HKCU entries for the toast (notification registration under `Software\Classes\AppUserModelId`), no admin rights.
