# Sprint 2 — Atmosphere and engines (M2)

2026-11-20 → · **Goal:** the ascent is flown through a real atmosphere — drag, max-Q, pressure-dependent engines —
on a vehicle that carries loads and breaks when over-stressed, with sound.
**GM approval:** standing (2026-11-20: "continue with sprints until the first slice is ready").

## Goal and done-when (gate 6)

1. The ascent program flies LV-1 to a 200 km orbit through the atmosphere with a visible max-Q throttle-down;
   the HUD shows Mach, dynamic pressure and the load margin; propellant margin is what a textbook predicts.
2. Flying it badly has physical consequences: a hard pitch-over near max-Q breaks the vehicle at a connection,
   the pieces fly on as their own vehicles, and the HUD says what failed and why.
3. Engines behave like engines: thrust and Isp change with altitude, a cut-off engine needs a restart, the plume
   widens as the air thins.
4. It sounds like a launch (Ben listens; headless runs stay silent), and the launch site reads as a coast.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Core: atmosphere model (standard atmosphere tables as data), ambient conditions, aerodynamics phase (drag, normal force, aero torque, Mach, q), rails/warp rules on the real atmosphere, ascent guidance through max-Q; LV-1 data to methalox | engineer (opus) | todo | | astrodynamicist review folded into the brief (formulas, losses, expected Δv 9.3–9.5 km/s) |
| T2 | Core: structural model (ADR-0018) — per-connection axial/shear/bending loads, limits as part data, break → separation, load read-out | engineer (opus) | todo | | after T1 (needs per-part force records) |
| T3 | Audio v0: `IAudioService`, flight soundscape, silent in headless runs | engineer (sonnet) | in progress | | dispatched early; swaps to real q after T1 |
| T4 | HUD M2 column: Mach, q, max-Q marker, load margin, engine state (restarts, flame-out), break-up alerts | engineer (opus) | todo | | after T1/T2 interfaces |
| T5 | Look: coast and ocean at the launch site, pad dressing, plume vs ambient pressure, staging and break-up effects, exposure/post pass, star map check | producer | todo | | editor-serial |
| T6 | Reviews (unity-reviewer, astrodynamicist), mission-runner evidence, gauntlet, status doc | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- LV-1 becomes methalox (the art is marked LOX/CH4); reference payload 13 t; rated ~17 t to LEO.
- No RCS yet: attitude outside the atmosphere stays on reaction torque until the lander needs translation (M4).
- Aerodynamics is a per-part reference-area model with shadowing along the stack (design §8); no lift surfaces.

## Log

- 2026-11-20 — Planned. T3 dispatched early (independent of the Core work).
