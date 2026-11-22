# Spatium — Project Status

> **Living document.** The single source of truth for where development stands. Update it whenever a phase,
> milestone or task changes state, and add a dated Activity Log entry. It carries only what is **currently true**;
> finished work moves to `docs/archive/`, rationale lives in ADRs. Size budget: `tools/docs/check-doc-budget.sh`.

- **Last updated:** 2026-11-20
- **Current phase:** Sprint 5 — M5 And back (in progress); M1–M4 built, awaiting Ben's verdicts
- **Current plan:** [`plans/2026-11-24-sprint-5-and-back.md`](plans/2026-11-24-sprint-5-and-back.md) · built, kept until
  their verdicts: [Sprint 4](plans/2026-11-23-sprint-4-to-the-moon.md),
  [Sprint 3](plans/2026-11-22-sprint-3-assembly.md), [Sprint 2](plans/2026-11-21-sprint-2-atmosphere.md),
  [Sprint 1](plans/2026-11-20-sprint-1-orbit.md)
- **Current focus:** Sprint 5 T1 (staging safety, UX review of M4), T2 (attitude-command limits, stage attitude
  thrusters), T3 (entry physics), T6 (cockpit) — **paused 2026-11-22 at the GM's request**; see the plan's Log to resume.
- **Overall health:** 🟢 The whole outbound mission runs in the game in one continuous scripted flight: assemble or
  pick LV-9 → launch window → orbit → plan and fly the injection → mid-course correction → lunar orbit → descent →
  landed on real lunar terrain. Verified by scripted headless captures only; nothing has been played by hand.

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
  math; Sun/Earth/Moon; Kepler orbits; patched conics behind `IGravityModel`; predictor; clock, coordinator and
  written-out phases; rigid multi-part vehicles (mass properties, staging, separation); propulsion vs ambient
  pressure; USSA76 atmosphere; aerodynamics (stack shadowing, slender-body lift, conical and heat-shield shapes);
  structural loads and break-up with tank pressure (ADR-0018); attitude control; ascent guidance in the step;
  rails handoff and warp limits; ground contact v0 (ADR-0020); **assembly model** (editable design, undo, symmetry,
  staging checks, checklist, design analysis on the flight code) and craft files (`Spatium.Meta`).
- **Engine side:** session loop; floating origin (ADR-0012); Earth through HDRP's sky (ADR-0021); the Moon's terrain
  patches, regolith and companion bodies in the sky (ADR-0024); launch site;
  vehicle views with plumes and smoke; cameras; map view; flight HUD with atmosphere and load read-outs (UX specs
  in `docs/ux/`); audio v0; flow Boot → Entry → Assembly ⇄ Sandbox with session requests; the assembly hall
  (camera, placement, snapping); craft storage on disk.
- **Content (generated — change the builders in `EditorTools/`, not the assets):** bodies, part catalogue, LV-1
  (three 16 m tanks, 495 t, 15.5 t to LEO), settings, the Entry/Assembly/Sandbox scenes, UI assets. Art from
  `tools/blender/` (procedural, validated): batch 1 (LV-1 parts, 3.7 m pad), batch 2 (9 m launcher family,
  spacecraft, 9 m pad — imported, not yet catalogue data); NASA imagery; CC0 textures; synthesised audio.
- **Tooling:** `tools/sim/core-test.sh` (Core tests without Unity, ~10 s), `tools/sim/engine-check.sh`,
  `tools/sim/run-mission.sh` (shipping-asset missions in Unity), `tools/art/unity-run.sh`,
  `tools/art/play-capture.sh <scenario>` (scenarios in `EditorTools/Dev/PlayCapture.cs`),
  `tools/blender/build_parts.sh`, `tools/gauntlet/gauntlet.sh`, doc budget check. Agents clone `Library/` into a
  worktree (`cp -Rc`) and run Unity headlessly there.

## Open items

| # | Item | Notes |
|---|------|-------|
| 1 | **GM decisions waiting (the producer proceeded on its recommendation; overturn any)** | (a) [ADR-0023](adr/0023-single-launch-lunar-mission-on-a-9m-super-heavy.md): the Moon mission flies on a 6,400 t, 9 m super-heavy because docking is out of scope — the alternative is to bring docking in; (b) LV-1 stretched to three 16 m tanks (lift-off T/W 1.44, payload 15.5 t) after the physics review; (c) assembly UX defaults (`docs/ux/2026-11-21-vehicle-assembly.md` §15); (d) ADRs 0020–0022. |
| 2 | **Gate 6 — Ben's verdicts** | M1 (Sprint 1 plan) and M2 (Sprint 2 plan). Fly: `Space` ignite/release, `G` ascent program, `M` map, `,` `.` `/` warp, `F10` revert. Listen: audio v0 has never been heard. |
| 3 | Sprint 2 | Built; gates 1–5 green; gate 6 (Ben) open. Look debts below. |
| 4 | Sprints 3 and 4 — M3 Assembly, M4 To the Moon | Built; gates 1–5 green; gate 6 (Ben) open. Debts on each board's last Log lines. |
| 5 | Look debts | Map globe dark; star map orientation unverified by eye; plume and smoke are first passes; land near the pad is plain. |
| 6 | Windows build module | Deferred by the GM (2026-11-20). |
| 7 | Meshy commercial-use rights | Unverified; not used — all parts are procedural Blender. |
| 8 | `IAssetService` refcount | No reference counting per address; add before a second consumer shares an address. |
| 9 | First player build | Pin graphics APIs, IL2CPP `link.xml`, shader stripping (planet and plume shaders). |
| 10 | Untested by automation | Real key presses and clicks; anything audible. |

## Activity Log

- **2026-11-21** — Sprint 4 (M4 To the Moon) built: one continuous mission from the Earth pad to the lunar surface runs
  in the game and in Core with the same numbers (landed 28 m from the site at 1.00 m/s, T+3 d 20:28); two code
  reviews and a physics review fixed; gauntlet 553 tests, 16 simulation guards. The vehicle closes the
  Earth–Moon–Earth budget with 0.03 t over the 10 % reserve.

- **2026-11-21** — Sprint 4 (M4) nearly built: ascent guidance across stages, manoeuvre nodes and multi-patch planning
  on the map, flight computer (EXEC, DESCENT) with its UI, lunar terrain from LOLA with per-leg contact, the Moon
  drawn from orbit to the surface (ADR-0024). In game: TLI by EXEC + MCC → periselene 110 km; descent lands 30 m
  from the site at 1.00 m/s using 2,034–2,047 m/s. Gauntlet 524 tests.

- **2026-11-21** — Sprint 4 T7b (Moon look, pass 2) on `sprint4/t7b-moon-look`: exposure metered on the sunlit ground
  (one home in `SkySettings`, the +1 EV hack gone), ground-bounce fill light, craters as shaded relief (elliptical,
  degraded, thinned below a few metres), regolith clasts, procedural rocks (visual only; none above 15 cm within 7 m of
  the vehicle), the lander's wide faint vacuum plume from per-engine data, dust ring under local gravity following
  origin shifts, dark-adapted night exposure, reviewer should-fixes (tunables, one shadow writer, stroke joints at
  import, `acos`-free relief floor). Awaits review and merge; the real-descent burst waits for T4.

- **2026-11-21** — Sprint 4 T7 built on `sprint4/t7-moon-surface` (ADR-0024): the Moon from LEO to the footpad — the sky's
  planet/companion rule, terrain patches from the Core height field below 400 km, a regolith shader with shader-only detail
  and lunar photometry, the Earth in the lunar sky, strut compression and leg deployment drawn, surface dust, `moon_*`
  capture scenarios. Gates 1–3, 5 green; review and GM verdict open.

- **2026-11-20** — Sprint 4 T9 (gate-4 review fixes) on `sprint4/t9-review-fixes`: keys gated by the UI in one place
  (typing in a node field no longer warps, resets the camera or opens the menu), next event no longer predicted every
  frame, cheaper drag frames, remaining Δv from sensed Δv, terrain loaded when a body is first reached (missing grids
  logged, not fatal), fetch-lola pinned, map presenter split, max diameter ignores stowed parts, ascent outcomes worded.
  Awaits merge.

- **2026-11-20** — Sprint 4 T5 (map planning) built on `sprint4/t5-map-planning`: target, nodes with gizmo and
  panel, patches and encounter read-outs on the map, TARGET/BURN blocks and ADI markers, warp to next event; a free
  return planned in game (3,160 m/s, periselene 110 km, return perigee 51 km). Awaits merge and gate 4.

- **2026-11-20** — Sprint 3 (M3 Assembly) built: assembly screen, entry screen, flight menu, catalogue data for 16
  new parts, a pad per vehicle, per-vehicle ascent programs, stock LV-9 with the lunar stack (reaches orbit in
  game), two review passes fixed; gauntlet 381 tests. Sprint 4 (M4) planned from the flight-dynamics brief and the
  planning-and-landing UX spec; T1–T3 dispatched.

- **2026-11-20** — Sprint 2: review fixes (T8) and physics fixes (T9) merged — tank pressure, design limit, new aero
  shapes, LV-1 stretched; shipping-asset missions run in Unity for the first time and pass. Sprint 3: assembly
  model (T1), assembly scene and flow (T2), art batch 2 and the taller LV-1 tower merged; gauntlet 318 tests.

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
