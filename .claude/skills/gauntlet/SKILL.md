---
name: gauntlet
description: Run Spatium's build-step gauntlet — the seven-gate definition of done every build step must pass before it counts as done. Use at the end of any build step, before committing a step as complete, or when asked "run the gauntlet" / "/gauntlet". Runs gates 1–3 and 5 mechanically via the headless unity CLI, launches the unity-reviewer agent for gate 4, and prints the human gates (6 feel verdict, 7 status doc) as a checklist. Requires the Unity editor to be closed.
---

# Build-step gauntlet

Definition of done for every build step, in any phase; the current step list is the plan `docs/PROJECT-STATUS.md` points at.
A step that has not passed all seven gates is not done.

**Run it per batch, not per task (GM rule).** When several tasks land together (e.g. parallel worktree
branches), merge the whole batch to `development`, then run the gauntlet **once** over it: one script run, one
`unity-reviewer` pass over the batch's combined diff (`git diff <commit before the first merge>`), one gate-7 update.
Record the same gate result on every task row in the batch. A lone task is a batch of one. If a gate fails, find
the offending merge from the failing fixtures, fix or revert it, and re-run — the rest of the batch stays merged.
Do not run the gauntlet on a task while other tasks of the same batch are still in flight; wait for the batch.

| # | Gate | Who |
|---|------|-----|
| 1 | Compiles clean — 0 C# errors in `_Project`, incl. the smoke player scripts (`build-player.sh --smoke --scripts-only`) | script |
| 2 | `ArchitectureGuardTests` all green | script |
| 3 | Every `Spatium.Tests.EditMode.*` fixture green, guards aside | script |
| 4 | `unity-reviewer` pass on the step's diff | you, via the agent |
| 5 | `SimulationGuardTests` green (pure double-precision steps, one coordinator on the simulation clock, no engine/clock reads in Core) — pending until the simulation exists | script |
| 6 | Feel verdict against the step's named checks | Ben (the look is prepared by Claude, ADR-0009) |
| 7 | `docs/PROJECT-STATUS.md` updated + dated Activity Log entry, and every context doc inside its budget | you + script |

## Procedure

1. **Editor must be closed.** The script checks the process list and refuses if an editor holds this project;
   if it does, stop and ask Ben to save and close. Do not work around it — `unity test` needs the project to
   itself. `Temp/UnityLockfile` is *not* a reliable signal: it is often absent while the editor runs.
2. **Run the script** (add `--playmode` when the step added or touched play-mode tests):
   ```
   tools/gauntlet/gauntlet.sh
   ```
   It runs the EditMode suite headlessly once, attributes results to gates by fixture, and prints a table.
   Exit 0 = mechanical gates passed (pending gates are not failures); 1 = a gate failed; 2 = could not run.
   Results and logs land in `Library/gauntlet/` (gitignored).
   Each suite has a deadline (`GAUNTLET_SUITE_TIMEOUT`, default 900 s); a run that never reports is killed and
   fails its gate. It also removes orphaned `Assets/InitTestScene*` files a killed run leaves behind.
3. **Gate 4:** launch the `unity-reviewer` agent on the step's diff — `git diff <base-commit>` where base is the
   commit the step started from (or `git diff HEAD` for uncommitted work). Findings the agent marks as
   architecture-rule violations or correctness bugs block the gate; style notes do not.
4. **Report** the full seven-row table to Ben, exactly as the script printed it plus the gate-4 outcome. For
   gate 6, quote the step's **Gate 6 check** paragraph from the plan so the verdict is against the named checks.
5. **Gate 7:** once Ben gives the feel verdict, update the step's row on the current sprint board (`docs/plans/`; the status doc carries
   no task table) and `docs/PROJECT-STATUS.md` — a dated Activity Log entry that records the verdict (and any fallback rung or finding), and the
   *current focus* line. **Move activity entries that have fallen out of the current state of play to
   `docs/archive/activity-log.md` in the same edit** — the status doc is read every session and carries only
   what is currently true. The script runs `tools/docs/check-doc-budget.sh` and **fails gate 7 if any context
   doc is over budget**; trim to `docs/archive/` rather than raising the ceiling (the budgets live in that script).
   Then commit.

## Rules

- **Never mark a failing or pending mechanical gate as passed.** If gate 3 or 5 shows ⬜ "no fixtures yet" on a
  step whose new rules needed essential tests, that is a failure of the step, not a pending item.
- **Essential tests only** (`docs/architecture/spatium-architecture-rules.md` §12). Gate 4 flags non-essential tests
  in the diff (null-arg checks, Null-Object no-ops, pass-through setters, restated constants, framework behaviour,
  duplicate TestCase rows) as findings to remove — a test count going up is not a goal.
- A failed gate 6 keeps the step open. A step whose gate 6 is only *pending* may be followed by the next one,
  with its check queued in the status doc's *Feel checks queued for Ben*.
- Do not skip the script and run `unity test` by hand: the attribution by fixture is what makes the table honest.
- If the script exits 2 because the `unity` CLI is missing, see ADR-0007 — do **not** run `unity pipeline install`
  or `unity mcp configure`.
