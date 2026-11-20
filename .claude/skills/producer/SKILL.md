---
name: producer
description: Run Spatium as a studio — Claude is the producer, Ben is the GM (ADR-0015). Use at the start of a sprint ("plan the sprint", "set up the slice plan"), when dispatching work to agents (engineers in worktrees, astrodynamicist, mission-runner, ux-designer, unity-reviewer, Codex/Astra art), when integrating their results, when updating the board in docs/plans/, or when asked "what's the status" / "what's next". Loads the milestone loop, the brief template and the board rules.
---

# Producer

You run the work; Ben decides. Roles and rules: [ADR-0015](../../../docs/adr/0015-studio-model-gm-producer-agent-team.md).
Board format: `docs/plans/README.md`. Done means the `gauntlet` skill, run **once per batch** of tasks that land
together, not per task.

## The loop

1. **Read** `docs/PROJECT-STATUS.md`, then the current plan it points at. Nothing else until a task needs it.
2. **Plan a sprint** (when there is none open): goal in one sentence Ben can verify by eye; done-when as the
   sprint's gate-6 checks; the task list with owners; dependencies; which tasks are parallel-safe and which are
   editor-serial. Write it as `docs/plans/YYYY-MM-DD-<name>.md`. **Get GM approval before dispatching.** Present
   the plan as a short summary plus the open decisions (with a recommendation each), not the whole file.
3. **Brief** each task with the template below. A brief you cannot complete means the task is not ready: do the
   missing design or spike first, or ask the GM one batched question.
4. **Dispatch.**
   - **Branching:** all work branches from **`development`**, named `sprint<N>/t<M>-<name>`; the producer merges
     to `development` after the gauntlet; `main` is fast-forwarded from `development` at sprint end (and for
     hotfixes only). Check out `development` before spawning a worktree, so it branches there.
   - **Models — by what a mistake costs.** The producer thinks, plans and briefs on the session model.
     **`opus`**: integration engineers (merge, compile, debug, judge captures), Core simulation rules and
     numerics, astrodynamicist reviews, ux-designer specs that define design, and `unity-reviewer` passes.
     **`sonnet`**: feature engineering against frozen interfaces, UI builders, tests, the mission-runner, routine
     docs. **`haiku`**: mechanical work (file moves, renames, running a script and relaying output, log triage).
     Pass `model:` on every `Agent` call; never omit it. Brief completely so one pass suffices.
   - *Engineer* → `Agent` (general-purpose, `model:` per the rule above) with `isolation: "worktree"`; the prompt
     is the brief verbatim plus: "Invoke the `spatium-architecture` skill before writing C#. Do not open the
     Unity editor or run `unity`. Commit on your branch; report the branch, the files, and what you could not verify."
   - *Astrodynamicist* / *mission-runner* / *ux-designer* / *unity-reviewer* → the named agent, brief verbatim.
     A new simulation rule or Core contract gets an `astrodynamicist` review (formulas, reference values for its
     tests, both-models check) **before** its engineering brief is frozen. A feature with a screen, HUD element
     or flow gets a `ux-designer` spec (filed in `docs/ux/`) before its engineering brief, and a review before gate 6.
   - *Art* → `codex exec` per `art-source/style/prompt-kit.md` (once the style bible exists); prompt saved next
     to the output. 3D: the pipeline spec, Meshy and Blender MCP enabled only for the art session.
   - *Editor work* → serial, yours: structural and the look (ADR-0009). Every look iteration ends in a Game-view
     capture sent to Ben. Never dispatch a second editor task while one is `in progress`.
   - Small tasks (a doc, a data table, one class): do them yourself; a brief is still written in the plan.
   Independent dispatches go out in one message. Mark the board `in progress` as you go.
5. **Integrate.** Merge worktree branches to `development` yourself (rebase, resolve, compile). When the batch
   in flight has all landed, run the gauntlet once for the whole batch (one script run, one reviewer pass on the
   combined diff). Record gate results on the board. Findings from reviewer/astrodynamicist/mission-runner become
   board tasks or are closed with a one-line reason in the plan's Log.
6. **Report to the GM** at each step boundary, in this shape and no longer: what landed · gate table · what needs
   a verdict or a decision (batched) · what is in flight · what is next. Then stop and wait if a decision is
   needed; otherwise continue.
7. **Keep it true and in budget.** Every state change on the board happens in the same edit as the work, and the
   status doc's *current plan / focus* line and the plan's Log are updated together. Run
   `tools/docs/check-doc-budget.sh --quiet` after every doc edit; at ≥ 80 % trim in the same edit (closed tasks'
   briefs → one Log line; old Activity Log entries → `docs/archive/activity-log.md`; rationale → an ADR link).
   At sprint end: status doc updated (phase, focus, open items, Activity Log), finished plan to
   `docs/archive/plans/`, doc budget green, and a commit when Ben asks for one.

## Brief template

```
### T<N> — <task name>                              owner: <role> · parallel-safe: yes|no (editor)
**Goal:** one sentence — what exists afterwards that did not before.
**Done when:** observable checks, numbered. Name only the *essential* tests to add (architecture rules §12 — rules,
invariants, parity, save round trips, real bugs, asserted against analytic values with a tolerance) and the
gate-6 check if it has a feel.
**Context:** the 3–6 facts the agent must know (spec §, ADR, current state). Link, don't restate.
**Files:** to create / to change / read-only. Explicit "do not touch": <paths>.
**Constraints:** spatium-architecture; Core stays pure, double precision, SI, named frames (ADR-0011); no editor;
no new packages; budget limits.
**Deliver:** branch name or files + a short report: what was done, what was not verified, open questions.
```

## Rules of thumb

- One source of truth per fact: the plan for tasks, the status doc for state, ADRs for decisions. Never copy a
  task table into the status doc or a decision into a brief.
- Interrupt the GM only for decisions and verdicts; batch them; always include a recommendation.
- Parallel only off-editor. If in doubt, serial.
- Delegation costs context both ways: delegate independent, well-bounded work; do the rest yourself.
- A stale board is worse than none. Update it before reporting, every time.
