# Plans — the sprint board

One file per sprint: `YYYY-MM-DD-<sprint-name>.md`. `docs/PROJECT-STATUS.md` points at the current one and
carries **no duplicate task list**. Finished sprints move to `docs/archive/plans/`. Budget: 48 KB each
(`tools/docs/check-doc-budget.sh`). The process is the `producer` skill ([ADR-0015](../adr/0015-studio-model-gm-producer-agent-team.md)).

## Sprint file layout

```
# Sprint N — <name>            (dates, goal in one sentence, GM approval date)
## Goal and done-when          (what Ben will see/do at the end; the gate-6 checks for the sprint)
## Board                       (the task table below)
## Briefs                      (one ### per task, the brief template from the producer skill)
## Decisions needed from the GM (batched questions with a recommendation each)
## Log                         (dated one-liners: dispatched / integrated / gate results / verdicts)
```

## Board table

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|

- **Owner:** `producer` · `engineer` (Claude subagent, worktree) · `astrodynamicist` · `mission-runner` · `ux` ·
  `reviewer` · `art` (Codex/Astra) · `GM`.
- **State:** `todo` → `briefed` → `in progress` → `integrating` → `gauntlet` → `done` | `blocked` | `dropped`.
- **Gates:** the seven gauntlet gates as a compact string, e.g. `1✅2✅3✅4✅5⬜6⏳7✅` (⬜ pending/not applicable,
  ⏳ waiting on Ben, ❌ failed). A task is `done` only when no gate is ❌ and gate 6 has Ben's verdict.
- **Parallel-safe** tasks (Core code, data, docs, art generation) may be `in progress` together; **editor** tasks
  (scene, MCP, `unity test`) are serial — at most one `in progress` at a time (ADR-0009).
