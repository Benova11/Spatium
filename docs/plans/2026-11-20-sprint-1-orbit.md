# Sprint 1 — Orbit (M1)

2026-11-20 → · **Goal:** a pre-assembled two-stage vehicle launches from a true-scale Earth, reaches orbit in
vacuum physics, and Ben can see the orbit on the map and time-warp around it — at the mood board's bar.
**GM approval:** standing, 2026-11-20 ("plan sprint 1 and continue with sprints until the first slice is ready").

## Goal and done-when (gate 6)

1. From the pad: ignite, lift off, pitch over, stage, reach a ≥ 180 km orbit by hand or by the scripted ascent.
2. Earth looks right from pad to orbit: sky, limb, terminator, clouds, sun, stars. No jitter at any altitude.
3. Map view shows Earth, the Moon's orbit, the vehicle's orbit with Ap/Pe markers; warp to 100,000× is smooth
   and one orbit later the vehicle is where Kepler says.
4. HUD reads altitude, speeds, Ap/Pe, throttle, propellant, stage, mission time and warp; no dev text.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T0 | Core math types, contracts spec, .NET fast test loop, dev branch | producer | done | 1✅3✅ | `docs/specs/2026-11-20-simulation-architecture.md`, `tools/sim/core-test.sh` |
| T1 | Spike: headless capture loop + Earth as HDRP sky from pad to orbit | producer | done | 1✅ | ADR-0020/0021/0022; `tools/art/unity-run.sh`; play mode boots headlessly |
| T2 | Core: bodies, frames, Kepler, ephemeris, patched-conics gravity, predictor v0 | engineer (opus) | done | 1✅2✅3✅4✅5✅6⏳ | |
| T3 | Core: clock, coordinator, phases, vehicle model, propulsion v0, integration, attitude control | engineer (opus) | done | 1✅2✅3✅4✅5✅6⏳ | |
| T4 | UX spec: flight HUD, map view, warp controls | ux | done | | `docs/ux/2026-11-20-flight-hud-and-map.md`; its 4 open questions accepted as recommended |
| T5 | Core: rails policy + handoff, SOI phase, launch hold/pad contact v0, telemetry, sim guards, ascent mission run | engineer (opus) | done | 1✅2✅3✅4✅5✅6⏳ | |
| T6 | Engine: runner, floating origin, scene mapper, body/part assets + mappers, input, camera, vehicle view, map, launch site | producer | done | 1✅2✅3✅4✅5✅6⏳ | |
| T7 | Art: procedural Blender parts for LV-1 + pad; Earth/Moon/star imagery (NASA public domain) | engineer (opus) + producer | done | 6⏳ | 12 parts, validator green, imported by `ArtImportBuilder` |
| T8 | UI: HUD + map overlay (UI Toolkit) per T4, follow-ups (T8b) | engineer (opus) | done | 1✅2✅3✅5✅4⏳6⏳ | reviewer pass on the HUD is in the delta review |
| T9 | Look pass v1, reviews, gauntlet | producer | done | 1✅2✅3✅5✅ | reviewer: REQUEST CHANGES → fixed (T10, T11); astrodynamicist findings fixed (T10) |
| T10 | Core fixes from the astrodynamics and code reviews (Moon/Earth data, closed-loop guidance, gimbal allocation, restart rule, exact clock, stage counter, module query) | engineer (opus) | done | 1✅2✅3✅5✅ | 140 Core tests; in-game ascent ends 200 × 200 km |
| T11 | Engine-side review fixes, settings assets, event queue, revert to launch | engineer (opus) | done | 1✅2✅3✅5✅ | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- Launch site: fictional facility on Florida's Atlantic coast class geography (28.5° N, 80.6° W), launching east.
- Frame-rate target 60 fps at 1440p on the development Mac. Name stays "Spatium".
- Vehicle contact is computed in Core (ADR-0020); no PhysX for vehicles in the slice.
- UI is UI Toolkit (ADR-0022): text-authored, renders to textures for cockpit displays.
- Hard-surface parts are procedural Blender Python for now: licence-clean while Meshy's terms are unverified.

## Log

- 2026-11-20 — Planned; T0 done; T2, T3, T4 dispatched; T1 started.
- 2026-11-20 — T1 done (sky spike: Earth through HDRP PBS + forked planet shader, verified by headless captures). T2 merged. T4 delivered. T7 parts agent dispatched. Synth audio v0 and fonts in.
- 2026-11-20 — T3 merged; T5 and T8 dispatched. T6: session runtime, map, sunlight-aware exposure, plume shader, ground detail in the planet shader. Tools: `tools/art/play-capture.sh` (scripted play-mode captures), `tools/sim/engine-check.sh` (1 s engine compile check).
- 2026-11-20 — T5 merged and wired. Fixed two HDRP integration bugs found in captures (planet units are km; sunlight needs a StaticLightingSky bound to the live profile) — noted in ADR-0021. Gauntlet gates 1, 2, 3, 5 green on the merged batch; gate 4 reviews dispatched.
- 2026-11-20 — T7, T8, T8b, T10, T11 merged. Gauntlet on the full merge: gates 1, 2, 3 (163 tests), 5 green. Delta review (HUD, audio, fixes) dispatched; its findings carry into Sprint 2. **Sprint closed pending gate 6 (Ben's verdict).** Captures in `art-source/review/sprint1/2026-11-20/`.
