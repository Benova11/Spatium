# Sprint 4 — To the Moon (M4)

2026-11-20 → · **Goal:** from a parking orbit the player plans a trans-lunar injection on the map, flies it, coasts
to the Moon, enters lunar orbit, descends and lands on its legs — by hand or with the flight computer's programs.
**GM approval:** standing (2026-11-20). Specs: `docs/specs/2026-11-22-m4-flight-dynamics-brief.md` (formulas,
reference values, acceptance numbers), `docs/ux/2026-11-22-planning-and-landing.md`.

## Done-when (gate 6)

1. LV-9 reaches orbit under the ascent program across a wide kick window and never stages into the spacecraft.
2. On the map: set the Moon as target, place a node, drag it to an encounter, read closest approach and lunar
   periapsis, execute the burn (by hand and with EXEC), warp to the sphere-of-influence change.
3. Enter lunar orbit, deorbit, land near the reference site with the descent program and by hand; a hard landing
   or a tip-over fails honestly.
4. The Moon looks right from orbit and on the surface at the mood board's bar.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Core: ascent guidance (UPFG-lite across stages, g-limit, cut-off freeze, perigee-insertion mode), `SensedDeltaV`, payload marker (`AscentStageLimit`) | engineer (opus) | in progress | | brief §A; `sprint4/t1-ascent-guidance` |
| T2 | Core: manoeuvre nodes, multi-patch prediction with events, encounter read-outs, target model, burn arithmetic, rails floor by latitude band | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | brief's reference values asserted (free return 3,158.7 m/s, SOI times, burn 578.9 s / lead 352.1 s); prediction 0.76 ms cold, 0.21 ms dragging, no allocation; not built: pre-SOI warp step-down; settings not yet on an asset |
| T3 | Core: lunar terrain (LOLA height data, C1 interpolation, normals) and per-leg contact (spring-damper, friction, tip-over, Landed hold), leg module | engineer (opus) | in progress | | brief §D–E; `sprint4/t3-terrain-contact` |
| T4 | Core: flight-computer programs — node execution (half-Δv ignition, in-step cut-off), descent program (braking → approach → terminal), surface read-outs (radar altitude, stop height, time to impact) | engineer (opus) | todo | | after T1 + T2 + T3 |
| T5 | Engine + UI: map planning (target, node gizmo, patches, encounter read-outs, node panel), burn read-outs, warp to event | engineer (opus) | built, awaiting merge | | UX §1–4, §7; `sprint4/t5-map-planning`; captures `plan_tli`, `plan_soi`; as built UX §16 |
| T6 | Engine + UI: landing instruments (surface column, STOP gauge, cross-pointer, legs), landing-site target, cameras | engineer (opus) | todo | | UX §5; after T3/T4 |
| T7 | Look: the Moon from orbit and on the surface (terrain rendering, regolith, lighting without atmosphere), lander plume and dust | producer + engineer | todo | | editor-serial captures |
| T8 | Reviews (unity-reviewer, astrodynamicist), mission-runner end to end (Earth → lunar landing), gauntlet, status | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- UX spec §14 defaults (EXEC never stages by itself; one program at a time on `G`/`C`; add-manoeuvre on `B`).
- Landing region: south-west Mare Tranquillitatis near 0.7° N, 23.5° E — close to, not at, the Apollo 11 site.
- The ascent program launches due east only in M4; the descent engine cuts at leg contact.
- TLI budget line becomes 3,221 m/s (free return 3,159 + 62 finite-burn loss); the vehicle has 4,061 m/s.

## Cut order if it runs long

UPFG mode for node burns → procedural surface detail → perigee-insertion mode → landing-site redesignation →
the high-resolution site tile. Never cut: per-leg contact, the payload marker, SOI and closest-approach events,
terrain-aware impact and rails floor.

## Log

- 2026-11-20 — Planned from the astrodynamicist's brief and the UX spec. T1, T2, T3 dispatched.
- 2026-11-20 — T2 merged; gauntlet 1✅ 2✅ 3✅ (420) 5✅; ascent and map scenarios pass. Finding for the orbits owner: coasting at ×1 re-propagates every step and drifts ~1e-13 relative per Kepler call (≈ 140 m/day near the Moon) → T4. T5 dispatched.
- 2026-11-20 — T5 built on its branch: planning read model and commands, map plan layer (patches in the focused frame, ghost, events, clutter, grid), gizmo and node panel, TARGET/BURN blocks, ADI markers, MNV hold, `;` warp to event. In game (dev start, LV-9 upper stack 257.5 t in a 200 km orbit in the Moon's plane): free return at 3,160.4 m/s, periselene 110.0 km, return perigee 50.9 km, burn 580.0 s, lead 353.3 s; `;` arrives at the SOI change with 0.00 s overshoot.
