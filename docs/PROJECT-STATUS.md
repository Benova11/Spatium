# Spatium — Project Status

> **Living document.** The single source of truth for where development stands. Update it whenever a phase,
> milestone or task changes state, and add a dated Activity Log entry. It carries only what is **currently true**;
> finished work moves to `docs/archive/`, rationale lives in ADRs. Size budget: `tools/docs/check-doc-budget.sh`.

- **Last updated:** 2026-11-20
- **Current phase:** Sprint 2 — M2 Atmosphere and engines (review fixes) and Sprint 3 — M3 Assembly (started)
- **Current plan:** [`plans/2026-11-22-sprint-3-assembly.md`](plans/2026-11-22-sprint-3-assembly.md) · Sprint 2:
  [`plans/2026-11-21-sprint-2-atmosphere.md`](plans/2026-11-21-sprint-2-atmosphere.md) · Sprint 1 (kept until its
  verdict): [`plans/2026-11-20-sprint-1-orbit.md`](plans/2026-11-20-sprint-1-orbit.md)
- **Current focus:** Sprint 2 gate-4 fixes (`sprint2/t8-review-fixes`), physics review running; Sprint 3 T1
  (assembly model), T2 (assembly scene), T4 (art batch 2) in flight.
- **Overall health:** 🟢 M1 and M2 run in the game: pad → ascent through the atmosphere → staging → orbit → map →
  warp, plus structural break-up; verified by scripted headless captures. Gate 6 (Ben's verdicts) is open.

---

## Start here — resuming work

**Always:** this file. Then, only what the task needs:

| If you are… | Read |
|---|---|
| writing or reviewing any C# | `docs/architecture/spatium-architecture-rules.md` — via the `spatium-architecture` skill |
| questioning scope or design | `docs/specs/2026-11-20-spatium-game-design.md` (ADRs 0016–0019) |
| planning or dispatching work | the `producer` skill + [ADR-0015](adr/0015-studio-model-gm-producer-agent-team.md) |
| doing art or audio work | `docs/specs/2026-11-20-art-asset-pipeline.md` + [ADR-0008](adr/0008-ai-assisted-art-pipeline.md) / [ADR-0010](adr/0010-audio-sourcing-and-pipeline.md) |
| about to re-open a settled decision | `docs/adr/README.md`, then the ADR |
| looking for how something got this way | `docs/archive/activity-log.md` |

## What exists

- **Unity `6000.6.7f1`**, HDRP 17.6, linear, Input System, Standalone IL2CPP, id `com.benefrat.spatium`. Packages:
  VContainer, MessagePipe, UniTask, Addressables, Input System, Newtonsoft, Burst/Collections/Mathematics, Test
  Framework, UI Toolkit (ADR-0022). Assemblies as in the rules §12.
- **Pure simulation (`Spatium.Core`, contracts in `docs/specs/2026-11-20-simulation-architecture.md`):** double
  math; Sun/Earth/Moon on Kepler elements; body frames; Kepler orbit maths; patched-conics gravity behind
  `IGravityModel`; trajectory predictor; clock, coordinator and written-out phases (control → rails handoff →
  propulsion → gravity → contact → integration → coast → reference frame); rigid multi-part vehicles from
  blueprints (mass properties, staging, separation); propulsion; attitude control; rails/off-rails handoff and
  warp limits; surface hold on the rotating body; ground floor v0 (ADR-0020); orbit read-out; gravity-turn guidance.
- **Engine side:** session loop with written-out presenter order; floating origin (surface-anchored near the
  ground, ADR-0012 as built); Earth through HDRP's sky with our planet shader (ADR-0021); launch site with pad,
  tower and apron; vehicle views from addressable part prefabs with plumes and a smoke trail; orbit camera; map
  view (bodies, orbits, predicted trajectory); flight HUD and map overlay (UX spec `docs/ux/`); ascent program
  (`G`); revert to launch (`F10`); input wrapper with the UX spec's bindings.
- **Content (generated — change the builders in `EditorTools/`, not the assets by hand unless noted):** body and
  universe assets, part catalogue and the LV-1 vehicle, settings assets, the Sandbox scene (`SandboxSceneBuilder`),
  UI assets. Art: 9 vehicle parts + 3 pad pieces from `tools/blender/` (procedural, baked, validated), NASA
  Earth/Moon/star imagery (`Art/Planets/PROVENANCE.md`), CC0 ground textures, synthesised audio v0 (not wired yet).
- **Tooling:** `tools/sim/core-test.sh` (Core tests without Unity, ~10 s), `tools/sim/engine-check.sh` (engine
  compile check, ~1 s), `tools/art/unity-run.sh` (headless editor method, with graphics, silent),
  `tools/art/play-capture.sh <scenario>` (scripted play-mode captures: `pad`, `ascent`, `hud`, `map_overlay`,
  `revert`), `tools/blender/build_parts.sh`, `tools/gauntlet/gauntlet.sh`, doc budget check. Agents may clone
  `Library/` into a worktree (`cp -Rc`) and run Unity headlessly there. Skills and agents as before.

## Open items

| # | Item | Notes |
|---|------|-------|
| 1 | **GM decisions waiting (the producer proceeded on its recommendation; overturn any)** | (a) [ADR-0023](adr/0023-single-launch-lunar-mission-on-a-9m-super-heavy.md): the Moon mission flies on a 6,400 t, 9 m super-heavy because docking is out of scope — the alternative is to bring docking in; (b) LV-1 payload 12 t after the switch to methalox; (c) assembly UX defaults (`docs/ux/2026-11-21-vehicle-assembly.md` §15); (d) ADRs 0020–0022. |
| 2 | **Gate 6 — Ben's verdicts** | M1 (Sprint 1 plan) and M2 (Sprint 2 plan). Fly: `Space` ignite/release, `G` ascent program, `M` map, `,` `.` `/` warp, `F10` revert. Listen: audio v0 has never been heard. |
| 3 | Sprint 2 remaining | Gate-4 fixes (T8, in flight); physics review; look debts below. |
| 4 | Sprint 3 — M3 Assembly | Planned; T1, T2, T4 in flight. |
| 5 | Look debts | Map globe dark; star map orientation unverified by eye; plume and smoke are first passes; land near the pad is plain. |
| 6 | Windows build module | Deferred by the GM (2026-11-20). |
| 7 | Meshy commercial-use rights | Unverified; not used — all parts are procedural Blender. |
| 8 | `IAssetService` refcount | No reference counting per address; add before a second consumer shares an address. |
| 9 | First player build | Pin graphics APIs, IL2CPP `link.xml`, shader stripping (planet and plume shaders). |
| 10 | Untested by automation | Real key presses and clicks; anything audible. |

## Activity Log

- **2026-11-20** — Sprint 2 T2 merged: structural loads and break-up (ADR-0018), slender-body lift, stage stack
  fixes. In game: 201.9 × 199.1 km with 1.26 t left; break-up works. Gauntlet 238 tests. Gate-4 review: REQUEST
  CHANGES (break-up edge cases) → T8. Sprint 3 planned and started.

- **2026-11-20** — Sprint 2 under way: atmosphere + aerodynamics + guidance in the step (T1), HUD atmosphere column
  and real-air effects (T4), second-review fixes (T7), audio v0 (T3) merged; gauntlet green (206+ tests).
  Reference mission spec → ADR-0023 (9 m super-heavy, flagged for the GM). Assembly UX spec written.

- **2026-11-20** — Sprint 1 (M1 Orbit) built: Core simulation (T2, T3, T5), engine side and map (T6), parts and
  pad (T7), HUD (T8/T8b), reviews and fixes (T9–T11). Gauntlet gates 1, 2, 3, 5 green; reviewer and
  astrodynamicist findings fixed or in the last fix branch. ADRs 0020–0022 added.

- **2026-11-20** — Phase 1: design session with the GM → game design v1 and ADRs 0016–0019. Real Solar System at
  true scale; near-future hardware; implied crew; part-by-part assembly; rigid vehicles with computed loads;
  manual flight plus guidance assists; external/map/cockpit views; visual planning tools; first slice Earth →
  Moon → Earth in six milestones with atmosphere, engine realism, re-entry, life support and comms; premium EA.
- **2026-11-20** — GM: mood board v1 **approved** (photoreal, grounded) — the reference for the style bible. HDRP
  Wizard run and first Play check done by Ben in the editor. Windows build deferred. Repo pushed to
  `Benova11/Spatium` (private).
- **2026-11-20** — Mood board v1: four Astra frames in `art-source/reference/mood/` (launch at dusk, orbit limb,
  lander on the surface, cockpit instruments), prompts alongside. The launch vehicle
  resembles existing commercial rockets — mood only, not a design to copy.
- **2026-11-20** — Phase 0: project created from Pond's setup template (docs, ADR process, SOLID rules, tooling,
  art pipeline, studio model), re-aimed at a desktop HDRP space-flight sim. ADRs 0001–0015 accepted. Headless
  scaffold ran clean; gauntlet gates 1–3 green (7 guards, 25 tests); reviewer pass APPROVE WITH NITS, findings 1–7,
  9, 10 fixed.
