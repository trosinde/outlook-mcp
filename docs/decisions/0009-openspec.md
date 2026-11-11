# 0009 – OpenSpec für die Meilensteine

- Status: angenommen (2026-11-11, Vorgabe Thorsten Rosin)

## Entscheidung

- Das Repo nutzt [OpenSpec](https://github.com/Fission-AI/OpenSpec) 1.17 (Schema `spec-driven`, Artefakte auf Deutsch), wie der AzDO MCP Manager.
- **Ein Change pro Meilenstein** unter `openspec/changes/<name>/` mit `proposal.md`, `design.md`, `tasks.md` und Spec-Deltas. Das Proposal ist der Plan, den der Nutzer freigibt.
- **Archiviert wird nach dem Merge** (`openspec archive <name>`). Erst dann gelten die Specs unter `openspec/specs/` als Stand des Systems.
- `docs/spec.md` und `docs/ui/` bleiben die verbindlichen Vorgaben. Die OpenSpec-Specs beschreiben das umgesetzte Verhalten und dürfen der Vorgabe nicht widersprechen; Abweichungen nur nach Rückfrage.
- **Entscheidungen** werden im `design.md` des Change begründet und – wie die Spezifikation verlangt – zusätzlich als `docs/decisions/NNNN-<titel>.md` abgelegt. `design.md` verweist darauf.
- Meilenstein 1 ist nachträglich als Change `m1-geruest` erfasst.
- Projektkontext und Regeln für die Artefakte stehen in `openspec/config.yaml`. Die Claude-Code-Befehle `/opsx:propose`, `/opsx:apply`, `/opsx:archive` usw. liegen unter `.claude/`.
