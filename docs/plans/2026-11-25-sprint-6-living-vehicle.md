# Sprint 6 — Living vehicle, and the slice made ready (M6)

2026-11-23 → · **Goal:** the First Slice is ready for the GM's hands-on review: the round trip is safe and legible to
fly by hand, its opening and its ending are at the mood board's bar, the vehicle lives (power, life support,
communications, attitude propellant), and a flight can be saved and resumed. **GM approval:** standing (2026-11-20).
Inputs: `docs/archive/reviews/2026-11-23-sprint-5-ux-gate.md`, the M6 systems brief
(`docs/specs/2026-11-24-m6-living-vehicle-brief.md`, in writing), Sprint 5's carried debts (its last Log line).

## Done-when (gate 6)

1. No single key press can end a mission; hints, next-event lines and burn read-outs are right at every milestone.
2. Losing the vehicle and finishing the mission each end on a screen that says what happened and what to do next.
3. The first 30 seconds give a goal, a launch window and a rocket kept in frame; pad, lift-off and ascent look like
   the dusk-launch mood frame.
4. Power, life support, communications and attitude propellant run through the whole mission with margins shown; a
   careless player can fail for a physical reason and is told why.
5. Quicksave and load at any point of the mission; a loaded flight continues identically.
6. The UX gate passes on a fresh `mission_round_trip`; a player build runs.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|---|---|---|---|---|
| T1 | UX gate fixes: staging confirm for any fuelled stage, hint triggers, next-event wording, burn block vs plan, lift-off stage row, map markers, bank formatter, vehicle-lost panel, splash moment and mission summary, PREP block, peaks/warp reason/chute rows, the first 30 seconds (mission button, pad window, launch camera framing) | engineer (opus) | merged | 1✅2✅(9)3✅(698)5✅(17) | `sprint6/t1-ux-gate-fixes` |
| T2 | Look: pad environment and dusk launch, lift-off ground cloud and ascent plume, lunar near field and terminator (16-bit relief), splash, near-surface sea, shield glow | engineer (opus) | merged | 1✅2✅(9)3✅5✅(17) | `sprint6/t2-opening-look` |
| T3 | UX spec for the living vehicle: power, life support, comms and RCS read-outs, alerts and failure wording, quicksave/load, settings | ux-designer | done | | `docs/ux/2026-11-24-living-vehicle.md` |
| T4 | Core: electrical power, life support, communications and signal delay, attitude propellant — warp-safe, with depletion events | engineer (opus) | merged | 1✅2✅(9)3✅(721)5✅(17) | `sprint6/t4-living-vehicle-core` |
| T5 | Save and load: file format with versioning, round trips at named mission points, quicksave/quickload | engineer (opus) | merged | 1✅2✅(9)3✅(733)5✅(17) | `sprint6/t5-save-load` (services; UI in T6b) |
| T6 | Systems UI per T3: SYSTEMS block, keys, alerts, warp stops, crew-lost panel, map, hall, cockpit page, summary lines, hints; the in-game nominal procedure and failure scenarios; T1's leftovers | engineer (opus) | merged (verifying) | | `sprint6/t6-systems-ui` |
| T6b | Save/load screens (`F5`/`F9`, catalogue, failures), CONTINUE, autosave triggers, the settings screen | engineer (opus) | in progress | | `sprint6/t6b-save-settings-ui` |
| T7 | Player build: IL2CPP `link.xml`, shader stripping, Addressables analysis, a smoke run of `mission_round_trip` in the player; frame cost at 1440p | engineer (opus) | todo | | |
| T9 | Look pass 2: launch cloud as volumetric billows (not puffs), night launch lit by the plume and floodlights (no halo rings), site ground detail and far colour, the lunar low-Sun banding (near patches' shading and exposure under a below-horizon Sun — re-diagnose), splash, near-surface sea | engineer (opus) | merged | 1✅2✅(9)3✅(733)5✅(17) | `sprint6/t9-look-pass-2` |
| T10 | Look pass 3: land beyond the site patch drawn as sea from altitude (square patch in blue ocean on every ascent), exhaust trail as beads and pink plume from afar, night pad ambient and cloud stipple, lunar near/far seam and near-patch detail, vehicle stipple in the dark, site vegetation, near sea | engineer (opus) | in progress | | `sprint6/t10-look-pass-3` |
| T11 | Sun-behind-approach as a Core rule (the reference mission already flies it: retrograde LLO, morning site, Sun behind; only the dev `descent` start had it ahead — fix the dev starts); in-game mission repeatability (landed heading differs between runs) and a commanded landing azimuth | engineer (opus) | in progress | | `sprint6/t11-afternoon-landing` (name kept) |
| T8 | Reviews (gate 4 on the sprint, astrodynamics on T4, UX gate re-run), audio pass by ear list for the GM, final captures, status | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- The UX gate's fixes come before the new systems: the slice must be safe to fly by hand first.
- M6 brief defaults (its GM questions, recommended option each): signal delay delays commands to uncrewed vehicles and is
  shown as information for crewed ones; comms gates nothing for crewed flight; three DSN-like stations with a 10° mask;
  crew incapacitation ends the mission (crew lost); thermal environment out of M6 (stated in design §8); dead-bands 2°
  coasting / 0.5° pointing; capsule RCS and consumables sealed until separation; data: LiOH 42 kg service + 3.2 kg
  capsule, MMH/NTO 300 kg on S2 and 150 kg on S3; saves bit-exact on the same build and platform only. Crew is 2.
- HDRP stays through the slice (maintenance mode upstream); pipeline-specific code stays behind the renderer
  interfaces; a URP port spike is proposed after M6.

## Cut order if it runs long

Signal-delay gameplay → comms gating → thermal environment (default out) → settings beyond reduce-motion → 1440p
profiling. Never cut: the staging confirm, the vehicle-lost and summary screens, power and life-support depletion
with their warnings, save round-trip identity.

## Log

- 2026-11-23 — Planned from the UX gate and Sprint 5's debts. T1 and T2 dispatched; the systems brief and T3 follow.
- 2026-11-23 — M6 systems brief delivered (`docs/specs/2026-11-24-m6-living-vehicle-brief.md`). Two findings on the build: a rails jump runs no simulation phase, so any new resource rule would consume nothing under warp — each rule gets one closed-form `Advance` called by the step and by the rails jump, with depletion events as jump boundaries; attitude torque is free and the stage thrusters' hosts carry no propellant. Key numbers: wings stowed after TLI → bus dead in 5.6 h; LLO eclipse and far-side LOS 46.5 of 117.8 min; CO₂ 0.60 kPa/h without removal → 12.6 h to incapacitation; capsule alone 0.96 kW (separate no earlier than EI − 1 h 50 m); a 0.1° dead-band burns 212 kg/day on the return coast vs 10.6 at 2°. T3 and T4 dispatched.
- 2026-11-23 — T3 delivered (`docs/ux/2026-11-24-living-vehicle.md`): SYSTEMS block in the left column, shadow and LOS rails on the map, keys `Alt+U` wings, `Alt+H` antenna, `Alt+B` dead-band, `F6` SYSTEMS, `F5`/`F9` save/load. Producer accepts its three GM-facing defaults (overturnable): capsule RCS sealed until separation with no automatic opening; saves on disk replace the in-memory checkpoints and `F9` takes two presses, a load arrives paused; on a dead bus the HUD stays and the cockpit goes dark. Its §17 model changes passed to T4 (battery empty time from the sun/shadow walk, pad umbilical link, wings/HGA torn off above their g limit, mission record systems fields and end-cause chain, target duration and phase times).
- 2026-11-23 — **T1 merged**: gauntlet 1✅2✅(9)3✅(698)5✅(17), LongRun 54/54 on the branch; `mission_round_trip` on the merged build (708 s) unchanged against Core (γ −6.500°, 7.41 g, 3.70 MW/m², splash 8.6 m/s); the mission takes 6 pilot presses (was 4: S7 TLI disposal and the return-stage jettison now confirm). Open, to T6: apex-first cause wording; γ `—` in PREP; `S13 CHUTES` label; powered-descent `est.` covers braking only (+303); `Restored` advisory missing; hint lifetime is wall-clock (survives warp); `REL AN dv 163 962 m/s` on the pad TARGET block; engage-by row overruns the node panel; SURFACE `elev` wrap; a saved design with target None reopens on the Moon; `lunar_liftoff` scenario's vehicle. Gate-4 leftovers: second `HintKind` switch, TEI command reading the HUD model, `StageStack` 800+ lines. To T2: dark blob around the capsule behind the summary; pad plain; night-launch frames black.
- 2026-11-23 — **T2 merged**: gauntlet green on the merged build (17 simulation guards); `descent` lands as before (25.1 m, 2,033.8 m/s). Coastal launch site, night/dusk launch lighting, volumetric plume, lit smoke, denser lunar rocks, heat-shield pattern, engraved cockpit labels, entry backdrop (a still). The player's first window from the default pad date is 22:46 UTC = near sunset — the dusk launch of the mood frame; only the scripted round trip (2031-03-26 01:15 UTC, Sun −22°) lifts off at night. Producer's verdict: structure right, not at the bar — smoke is clustered puffs, night frame mostly black with lamp halo rings, ground blurs beyond 2 km, lunar banding unchanged (the far-relief diagnosis was wrong), splash and near sea still grey → **T9**.
- 2026-11-23 — T9 dispatched. Push needed `http.postBuffer` raised (repo-local config): the site ground rings are 3–4 MB YAML mesh assets outside LFS — T9 moves generated meshes to LFS/binary.
- 2026-11-23 — **T4 merged**: content regenerated (`-forceContent`), gauntlet 1✅2✅(9)3✅(721)5✅(17); LongRun 60/60 on the branch (round trip twice bit-identical with the systems state hashed; warp parity −9.35e-7). Nominal mission in Core: SoC ≥ 58.8 % everywhere and 94.8–100 % on the trans-Earth coast under the new SUN hold; at jettison O2 15.4 / water 40.7 / LiOH 23.2 kg, R RCS 265 kg; splash SoC 85.1 % (43.0 % after 4 h), capsule RCS 46.5 kg; coverage 89.8 %; return stage +0.50 t over reserve. Failures: wings stowed → bus dead T+5.66 h → crew lost T+18.25 h; edge-on 5.68 h; separation at EI − 4.5 h → bus dead 0.49 h before EI; 0.1° dead-band → R empty 1.46 d after TEI. A 24 h surface stay on the landed heading kills the bus at ≈ 23.7 h (stated in the hall analysis and read-outs). Producer decision: LV-1 payload 15.5 → 15.35 t (its shared upper tank gained 150 kg of RCS propellant). Cut: command delay for uncrewed vehicles (informational), HGA lock-on delay, deployed-wing drag. **In game `mission_round_trip` now fails** (`found no landing pass with the Sun 7-15 deg up` — the scenario does not fly the wing/SUN-hold procedure yet) → T6. T5 and T6 dispatched.
- 2026-11-23 — **T5 merged**: gauntlet 1✅2✅(9)3✅(733)5✅(17) incl. the Unity-only save-service and scope-resolve tests; `checkpoint_revert` and `pad_mission` run in game; LongRun 61/61 on the branch. The round trip saved and reloaded at 13 points continues bit-identically; saves ≤ 0.66 MB, ~1 ms snapshot on the main thread (.NET figures). Autosaves on disk replace the in-memory checkpoints. Headless capture runs now isolate saves (`SPATIUM_SAVE_ROOT`; the first run wrote two autosaves into the player's save folder — removed). To T6/T6b: `F10` → `IRevertCommands.RevertToLaunch`; a HintFeed save section; the load advisory; periodic and leaving-flight autosave triggers; CONTINUE from the entry screen (needs a launch section in the save); autosave moments vs UX §11.2's list; head-only listing later.
- 2026-11-23 — **T9 merged**: gauntlet 1✅2✅(9)3✅(733)5✅(17); `descent` lands 25.2 m / 2,034.0 m/s (the 0.1 m / 0.2 m/s shift is T4's RCS mass). Dusk lift-off now a continuous lit cloud; lunar banding cause measured (Earth's 60 km twilight band used for the airless Moon → exposure ~6 EV too open) and fixed; halo rings fixed (beam shader). Producer's verdict: opening close to the bar at dusk; still wrong → **T10**. New finding → **T11**: the reference mission's powered descent starts in the dark (prograde approach into sunrise; Apollo flew with the Sun behind) — `descent/03_braking` is near-black.
- 2026-11-23 — T6 merged locally (branch: gauntlet 747 tests, LongRun 61/61; in-game round trip reaches the summary with systems numbers = Core). T6b and T11 dispatched. **Correction:** the producer's "descent starts in darkness" finding was wrong for the reference mission — it came from the dev `descent` scenario (prograde orbit moved to the lunar morning); the real mission arrives retrograde and lands in the morning with the Sun behind, PDI at Sun ≈ 27°. T11 re-scoped: make the rule explicit in Core, fix the dev starts, and fix the in-game repeatability (landed heading 85.7 % vs 62.7 % surface SoC between runs).
