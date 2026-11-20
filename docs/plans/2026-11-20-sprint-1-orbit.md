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
| T1 | Spike: headless capture loop + Earth as HDRP sky from pad to orbit | producer | in progress | | editor-serial; outcome → ADR-0021 |
| T2 | Core: bodies, frames, Kepler, ephemeris, patched-conics gravity, predictor v0 | engineer (opus) | in progress | | spec §3 |
| T3 | Core: clock, coordinator, phases, vehicle model, propulsion v0, integration, attitude control | engineer (opus) | in progress | | spec §4–5 |
| T4 | UX spec: flight HUD, map view, warp controls | ux | in progress | | `docs/ux/` |
| T5 | Core: rails policy + handoff, SOI phase, launch hold/pad contact v0, telemetry, sim guards, ascent mission run | engineer (opus) | todo | | after T2+T3 merge |
| T6 | Engine: runner, floating origin, scene mapper, body/part assets + mappers, input, camera, vehicle view | producer + engineer | todo | | after T3 contracts land |
| T7 | Art: procedural Blender parts for the test vehicle + pad; Earth/Moon/star textures (NASA public domain) | producer | todo | | pipeline gate v0 |
| T8 | UI: HUD + map (UI Toolkit) per T4 | engineer (sonnet) + producer | todo | | after T4, T6 |
| T9 | Look pass, audio v0 (muted in headless runs), gauntlet, astrodynamicist + reviewer pass | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- Launch site: fictional facility on Florida's Atlantic coast class geography (28.5° N, 80.6° W), launching east.
- Frame-rate target 60 fps at 1440p on the development Mac. Name stays "Spatium".
- Vehicle contact is computed in Core (ADR-0020); no PhysX for vehicles in the slice.
- UI is UI Toolkit (ADR-0022): text-authored, renders to textures for cockpit displays.
- Hard-surface parts are procedural Blender Python for now: licence-clean while Meshy's terms are unverified.

## Log

- 2026-11-20 — Planned; T0 done; T2, T3, T4 dispatched; T1 started.
