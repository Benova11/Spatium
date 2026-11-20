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
| T2 | Core: manoeuvre nodes, multi-patch prediction with events (SOI, closest approach, impact on terrain), encounter read-outs, target model, rails floor by latitude band | engineer (opus) | in progress | | brief §B–C, §H; `sprint4/t2-nodes-prediction` |
| T3 | Core: lunar terrain (LOLA height data, C1 interpolation, normals) and per-leg contact (spring-damper, friction, tip-over, Landed hold), leg module | engineer (opus) | in progress | | brief §D–E; `sprint4/t3-terrain-contact` |
| T4 | Core: flight-computer programs — node execution (half-Δv ignition, in-step cut-off), descent program (braking → approach → terminal), surface read-outs (radar altitude, stop height, time to impact) | engineer (opus) | todo | | after T1 + T2 + T3 |
| T5 | Engine + UI: map planning (target, node gizmo, patches, encounter read-outs, node panel), burn HUD, program selector, warp to event | engineer (opus) | todo | | UX §1–4, §6–7; after T2 (interfaces) |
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
