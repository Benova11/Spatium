# ADR-0015: Studio model — Ben as GM, Claude as producer, a small agent team

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [ADR-0009](0009-agent-division-of-labour.md), `gauntlet` skill, `producer` skill, `docs/plans/README.md`, Pond ADR-0017, Riser ADR-0046

## Context

Spatium is a solo project with several AI agents. The work splits into streams that need different expertise
(pure simulation code, orbital mechanics and physics correctness, headless mission runs, rendering, UX, art) and
that can partly run in parallel. Running them ad hoc loses track of what is in flight, re-explains context, and
risks two agents in the Unity editor at once. Pond and Riser run this studio model already.

## Decision

We run Spatium as a small studio with fixed roles:

| Role | Who | Owns |
|---|---|---|
| **GM** (general manager) | Ben | Vision, priorities, every design and feel verdict (gate 6), release calls. Approves each sprint plan; is asked only for decisions, never for execution. |
| **Producer** | Claude (main session) | Plans sprints, writes briefs, dispatches work, integrates results, runs the gauntlet, keeps `docs/PROJECT-STATUS.md` true. Does all editor work (ADR-0009) and small code/docs tasks itself. |
| **Engineers** | Claude subagents (worktrees) | `Spatium.Core` and services code against a brief; always `spatium-architecture`; never the editor. |
| **Astrodynamicist** | `astrodynamicist` agent | Orbital mechanics, flight dynamics and numerical-methods fact-check; reference values for tests; honest-simulation review. Advisory; no code. |
| **Mission-runner** | `mission-runner` agent | Headless scripted missions with fixed seeds → conservation, parity and performance report (feeds gate 5). |
| **UX designer** | `ux-designer` agent | Flows, HUD and planning-tool specs, reviews of built screens. Advisory; no code. |
| **Reviewer** | `unity-reviewer` agent | Gate 4. |
| **Art department** | Codex/Astra (`codex exec`) | 2D image generation (ADR-0009). |

Rules:

1. **Everything flows through a brief.** A task given to an agent is a written brief (template in the
   `producer` skill). The brief is the only context the agent gets, so it is complete or the task is not ready.
2. **Parallel only off-editor.** Core code in git worktrees, data, docs and art generation may run concurrently.
   Anything that opens the Unity project (editor MCP, `unity test`, scene work) is **serial**. Integration is the
   producer's job.
3. **Branches.** `main` is releasable; `development` is integration. Tasks branch from `development`
   (`sprint<N>/t<M>-<name>`) and merge back after the gauntlet; `main` is updated at sprint end.
4. **The board is the plan.** Each sprint is one plan file in `docs/plans/`; the status doc points at the current
   one and carries no duplicate task list.
5. **The gauntlet defines done**, run once per batch of tasks that land together.
6. **The GM is interrupted only for decisions.** The producer batches questions, presents options with a
   recommendation, and otherwise proceeds.
7. **Models by what a mistake costs.** `opus`: integration, Core simulation rules, astrodynamics review, design-
   defining UX, reviewer passes. `sonnet`: features against frozen interfaces, UI, tests, mission runs, routine
   docs. `haiku`: mechanical work.

## Alternatives considered

- **Keep one thread, no roles** — context is re-explained every session; no parallel streams. Rejected.
- **Fully autonomous multi-agent workflows per task** — opaque and token-hungry with a human verdict on every
  step. Rejected as the default; the `Workflow` tool may be used inside a sprint for clearly independent fan-out
  when Ben asks.

## Consequences

- **Positive:** work is planned and visible; agents get complete context; Ben's time goes to decisions.
- **Negative:** writing briefs costs producer time; a stale board is worse than none.
- **Follow-ups:** a headless mission runner (`tools/sim/`) once the simulation exists; the `development` branch
  is created with the first sprint.
