# Design: m3-write-tools

## Gate

```mermaid
sequenceDiagram
    participant C as Client
    participant G as ToolGate (Core)
    participant P as Policy
    participant A as Approval (Manager: dialog + toast)
    participant S as Store (adapter)
    participant L as Audit (SQLite)
    C->>G: tools/call
    G->>P: level(tool, read-only, session exceptions)
    alt blocked
        G-->>C: DENIED_BY_POLICY (tool is not listed anyway)
    else ask
        G->>A: request(tool, client, account, recipients, subject, text start)
        A-->>G: approved / denied / timeout
    end
    G->>S: execute (only when allowed or approved)
    G->>L: time, client, tool, params without body, result, approval, by whom
    G-->>C: result
```

Every tool is registered through the gate; there is no other path to a store. Read tools are audited too.

## Decisions

| # | Decision | Alternatives considered | File |
|---|---|---|---|
| D1 | Rights stored per group (Mail lesen, Mail ändern, Mail senden, Mail löschen, Kalender lesen/ändern/senden/löschen) with optional per-tool override; effective level = override ?? group | per tool only (template shows groups); groups only (spec wants per tool) | `docs/decisions/0013-rechte-gruppen.md` |
| D2 | `calendar_update` is in «Kalender ändern» (allowed) but asks whenever the appointment has attendees other than the user | separate group | same |
| D3 | Approval dialog is the decision; the toast is a second way to answer, both end the same request; first answer wins | toast only (Focus Assist hides it) | `0014-freigabe-dialog-toast.md` |
| D4 | Toast via Microsoft.Toolkit.Uwp.Notifications with HKCU registration; manager TFM `net10.0-windows10.0.17763.0` | Windows App SDK (much larger); balloon without buttons (owner chose buttons) | same |
| D5 | Audit in SQLite with one table, parameters stored after removing `body`/`text` fields; subject and recipient count kept (template screen 5 shows them) | JSON lines file (no filter/query for M4) | `0015-protokoll.md` |
| D6 | settings.json: schema version 1, unknown keys kept, written via temp file + `File.Replace` | registry (spec says file) | `0016-einstellungen.md` |
| D7 | Markdown → HTML with Markdig, raw HTML disabled, links kept | passing HTML through (prompt injection could hide content) | `0017-markdown-html.md` |
| D8 | `delete_safe` deletes only own appointments without other attendees; meetings with attendees → `INVALID_ARGUMENT` pointing to cancel/decline (owner decision) | subject/time check | `0013-rechte-gruppen.md` |

## Risks

- Object Model Guard on the owner's machine: send/reply/recipient resolution may prompt or be refused → `SECURITY_PROMPT`.
- Toast activation needs the manager running; it always is while a request waits.
