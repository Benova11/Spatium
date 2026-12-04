# Spatium — Project Status

> **Living document.** The single source of truth for where development stands. Update it whenever a phase,
> milestone or task changes state, and add a dated Activity Log entry. It carries only what is **currently true**;
> finished work moves to `docs/archive/`, rationale lives in ADRs. Size budget: `tools/docs/check-doc-budget.sh`.

- **Last updated:** 2026-12-04
- **Current phase:** **The builder ([ADR-0025](adr/0025-the-builder-a-launch-company-game.md)).** Spatium is a
  launch-company game — concept: [`specs/2026-11-25-company-game-concept.md`](specs/2026-11-25-company-game-concept.md).
  The year-one prototype is built (Sprints 7–8) and **waits for the GM to play a year** (gate 6).
- **Current plan:** [`plans/2026-11-30-sprint-8-year-one-on-screen.md`](plans/2026-11-30-sprint-8-year-one-on-screen.md) ·
  foundations: [7](plans/2026-11-29-sprint-7-year-one-foundations.md) ·
  Sprints 1–6 are built and kept as the Test Range's content: [6](plans/2026-11-25-sprint-6-living-vehicle.md),
  [5](plans/2026-11-24-sprint-5-and-back.md), [4](plans/2026-11-23-sprint-4-to-the-moon.md),
  [3](plans/2026-11-22-sprint-3-assembly.md), [2](plans/2026-11-21-sprint-2-atmosphere.md), [1](plans/2026-11-20-sprint-1-orbit.md)
- **Current focus:** the GM's playtest of year one — sheet: [`ux/2026-11-30-year-one-playtest-sheet.md`](ux/2026-11-30-year-one-playtest-sheet.md);
  build: `Builds/macOS/Spatium.app`; the session log (JSONL) lands in the app's data folder under `playtest/` (the
  Record screen shows the path). His answer decides Sprint 9: another year, or challenge flights with a light company.
- **Next session starts here:** nothing is running and no worktree is open. Wait for the GM's verdict, then plan
  Sprint 9 with the `producer` skill. Until then, safe work: a `unity-reviewer` pass on T7's diff
  (`be9b2a70^2`), item 12, the UX gate's recommended list.
- **The repository is public** (github.com/Benova11/Spatium, default branch `development`, `README.md` is its front
  page): commit nothing private; keep the README's test counts and limits true when they change.
- **Overall health:** 🟢 A year of the company plays from the pad to the Record in scripted headless captures:
  opening flight watched live → Board with the map → Jobs and Manifest → Design desk with Prove → first flights flown
  in the launch scene by the proof's program → rival, stops, news → Record. Every payload and reserve comes from a
  stored proof flown on the real simulation. The Test Range still flies the whole Earth–Moon–Earth mission. Nothing
  has been played by hand: real keys, clicks, audio and the standalone app are unverified.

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
- **The company game (ADR-0025):** pure `Spatium.Company` (year one on real numbers — `year-one-real`; commands,
  proofs in state, rival, events; the command log replays bit for bit); `Core/Headless`, `Core/Proving`,
  `Core/Sheets`, `Core/OrbitalAssets`; in the app: company scope and saves, flow Board ⇄ Jobs ⇄ Design ⇄ Watch →
  Record, proofs flown on background threads, the Watch scene, playtest telemetry (`IPlaytestLog`). Screens:
  `docs/ux/2026-11-29-year-one.md`. Captures: `tools/art/play-capture.sh company_year|company_board|company_desk|company_watch`.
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
| 4 | Sprints 3, 4 and 5 — M3 Assembly, M4 To the Moon, M5 And back | Built; gates 1–5 green; gate 6 (Ben) open. Debts on each board's last Log lines. |
| 5 | Look debts | Pad environment (flat plain, untextured pad, noon light), lift-off and ascent plume, lunar near field and terminator banding (8-bit relief), splash, near-surface sea, shield glow disc, map globe dark, star map orientation unverified by eye. |
| 6 | Windows build module | Deferred by the GM (2026-11-20). |
| 7 | Meshy commercial-use rights | Unverified; not used — all parts are procedural Blender. |
| 8 | `IAssetService` refcount | No reference counting per address; add before a second consumer shares an address. |
| 9 | Player build | Builds and smoke-flies in batch mode (`tools/player/`). Open: a windowed run for frame cost at 1440p (needs the Mac unlocked); the scripted round trip cannot run in a player. |
| 10 | Untested by automation | Real key presses and clicks; anything audible. |
| 11 | **Year-one prototype — gate 6 (the GM plays a year)** | Measured against the concept §7 bar. Known: year two is not modelled; high orbit is arithmetic, not flown; the Halcyon line does not pay back in year one; the rival's assets and route payloads are not on the map; no Cinemachine; a shortfall ends at staging; 16:10 and ultrawide never captured. Reviews: `docs/archive/reviews/2026-11-30-sprint-8-*.md`. |
| 12 | Company debts | The fairing-load note (moves every recorded number — its own task); a flight save named `company` collides with the company slot; Undo is on no screen (and `WatchFiling` matches by flight number only); `WatchSettings`/`BoardSettings` are code defaults; review nits A-N2/3/4/6/7, C-N1–N7; UX gate's recommended list. |

## Activity Log

- **2026-12-04** — The repository went public as the GM's portfolio piece: `README.md` added, default branch set to
  `development`, description and topics set. LongRun on merged `development`: Core 85/85, Company 9/9.

- **2026-11-30** — Sprint 8 built and merged (gauntlet 1018 tests, 17 simulation guards): proofs behind every company
  number, the year on real numbers (a 400 t Wren, 11.4 t to low orbit), the company in the app with saves, Board with
  a map, Jobs and Manifest, Design desk, Watch (a first flight flown live by the proof's program), the Record,
  playtest telemetry. Three gate-4 passes and a UX gate; all blockers fixed (a stranded Watch, a go booked late,
  desk Cancel and Undo, a late Manifest slot with no warning). Waiting for the GM's year.

- **2026-11-29** — Sprint 7 foundations built and merged (gauntlet 920 tests, LongRun 72 + 8): Prove (`Core/Headless`,
  `Core/Proving` — 24 of 49 sheet designs fly, 25 refused with a reason), sheet → vehicle with load-sized structure and
  an instant estimate that agrees with Prove on 47 of 49 (`Core/Sheets`), orbital asset records and ephemeris
  (`Core/OrbitalAssets`), the pure company game of year one (`Spatium.Company`), the UX spec. None of it is on screen
  or registered in App yet. Sprint 8 drafted.

- **2026-11-29** — Direction changed to a launch-company builder (ADR-0025) after the GM's hands-on verdict on the
  flight slice and two design rounds with red-team reviews. A spike showed the ascent autopilot flies 3–6 of 49
  generated designs as it is and all 25 flyable ones with a short per-design search. Sprint 7 opened.

- **2026-11-24** — Sprint 6 (M6 Living vehicle, and the slice made ready) built: UX-gate fixes, launch site and look
  passes, power / life support / communications / attitude propellant, save and load with their screens, settings, the
  Sun-behind landing rule, a macOS IL2CPP player with a smoke flight. Reviews found and fixed, among others: read-outs
  that wrote simulation state (a HUD forecast changed the vehicle's mass), a false terrain warning in nominal braking,
  EXIT claiming a save that failed, a cabin larger than its capsule (8 → 3 m³), a landed vehicle reading as occulted.
  Gauntlet 805 tests, 17 simulation guards, LongRun 61/61; `mission_round_trip` splash 8.6 m/s at T+6 d 21 h 38 m.

- **2026-11-23** — Sprint 5 (M5 And back) built: staging rules, attitude-command limits, entry physics with radiative
  heating, parachutes and water contact, lunar ASCENT and ENTRY programs, return planning, checkpoints, mission record,
  cockpit view, entry/sea/splash look. `mission_round_trip` flies Earth → Moon → Earth in the game matching Core
  (splash 8.58 m/s in the ocean at T+6 d 21 h 38 m, return stage +0.45 t over reserve). Gauntlet 663 tests, 16
  simulation guards, 54 LongRun missions; two code reviews, an astrodynamics review and a UX gate (not yet passed).
