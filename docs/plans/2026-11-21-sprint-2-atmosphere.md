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
| T1 | Core: atmosphere model, ambient conditions, aerodynamics phase, guidance through max-Q run per step inside the simulation, missions that fly the shipping vehicle; LV-1 to methalox | engineer (opus) | gauntlet | 1✅2✅3✅5✅4⏳6⏳ | merged; 177 Core tests; in-game ascent through the atmosphere ends 200 × 200 km; LV-1 payload now 12 t (methalox fits less in the tanks) |
| T2 | Core: structural model (ADR-0018), slender-body lift, stage stack fixes, fairing ejection | engineer (opus) | gauntlet | 1✅2✅3✅5✅4⏳6⏳ | merged; nominal peak 57 %; held 12° at max-Q reaches 89 % and holds (accepted); ~25° flown or a hard pitch-over breaks at the interstage; break-up verified in the game (`play-capture.sh breakup`) |
| T3 | Audio v0: `IAudioService`, flight soundscape, silent in headless runs | engineer (sonnet) | gauntlet | 1✅2✅3✅5✅4⏳6⏳ | merged; unheard — Ben listens; swaps to real q after T1 |
| T4 | HUD M2 column, aerodynamic data on shipping parts, audio/smoke/plume on the real air | engineer (opus) | gauntlet | 1✅2✅3✅5✅4⏳6⏳ | merged; HUD reads the Core structure model |
| T5 | Look: coast and ocean at the launch site, pad dressing, plume vs ambient pressure, staging and break-up effects, exposure/post pass, star map check | producer | todo | | editor-serial |
| T6 | Reviews (unity-reviewer, astrodynamicist), gauntlet, status doc | producer | in progress | 1✅2✅3✅5✅ | gauntlet on the full merge: 238 unit tests, 12 sim guards; both reviews dispatched |
| T7 | Engine-side findings of the second review | engineer (opus) | gauntlet | 1✅2✅3✅5✅4⏳ | merged |

## Decisions taken by the producer under the standing approval (GM may overturn)

- LV-1 becomes methalox (the art is marked LOX/CH4); reference payload 13 t; rated ~17 t to LEO.
- No RCS yet: attitude outside the atmosphere stays on reaction torque until the lander needs translation (M4).
- Aerodynamics is a per-part reference-area model with shadowing along the stack (design §8); no lift surfaces.

## Log

- 2026-11-20 — Planned. T3 dispatched early (independent of the Core work).
- 2026-11-20 — Audio v0 merged. Second review of Sprint 1's delta: REQUEST CHANGES (22 findings) → Core items added to T1, engine items to T7. Look: coast at the launch site; painted cloud layer fades near the surface. In-game ascent verified at 200 × 200 km after the tail-off fix.
- 2026-11-20 — T1 and T7 merged; gauntlet on the merge: gates 1, 2, 3 (206 tests), 5 green. T2 and T4 dispatched. Long-lead for M3–M5 started: reference lunar mission + catalogue requirements (astrodynamicist), vehicle-assembly UX spec (ux).
- 2026-11-20 — T2 and T4 merged; in-game: ascent 201.9 × 199.1 km with 1.26 t left; break-up scenario works. Gauntlet gates 1, 2, 3 (238), 5 green. Reviews dispatched. T5 (look) partly done: coast, plume expansion; remaining items carried as look debts.
- 2026-11-20 — Gate 4: REQUEST CHANGES, 19 findings (held piece pinned after a break, stale loads after a break, ascent program staging after a break, stale stage labels, tunables as Core constants, shipping-asset missions never run) → T8 `sprint2/t8-review-fixes` (engineer, opus, in progress); `run-mission.sh` being run by the producer.
- 2026-11-20 — `run-mission.sh` run for the first time: shipping LV-1 flies to 202.2 × 199.2 km, same orbit at 30/60/144 Hz × warp 4; all missions pass.
- 2026-11-20 — Astrodynamicist review: atmosphere and engines correct. Findings → T9 `sprint2/t9-physics-fixes` (engineer, opus, in progress): frustum shape, nose CP per shape, cross-flow, drag data, per-part base drag, blunt-capsule lift, limit rule with tank pressure and a 1.4 design factor, tank volumes from geometry, LV-1 lift-off T/W 1.94 → 1.35–1.5 by stretching stage 1 (payload re-derived), loss bookkeeping. Carried to Sprint 4: per-blueprint ascent programs and a PEG law with coast for LV-9's third stage; hot staging.
- 2026-11-20 — T8 merged: all 19 gate-4 findings fixed (a held vehicle that splits keeps only its supported piece held; loads re-evaluated after a break; ascent program disengages on a break; guidance tunables on settings). Gauntlet 1✅ 2✅ 3✅ (240) 5✅; in-game ascent 201.9 × 199.1 km. Delta re-review runs with T9's merge.
- 2026-11-20 — T9 merged: frustum and heat-shield shapes, nose CP per shape, cross-flow, drag data, tank pressure + design compressions + design limit (failure / 1.4), tank volumes from geometry, loss bookkeeping. LV-1 stretched to three 16 m tanks: 495.4 t, T/W 1.44, payload 15.5 t, 70.6 m. In game: 201.4 × 199.6 km at T+355 s, max-Q 34.6 kPa at 8.5 km / Mach 1.25, 1.11 t left. Loads: nominal peak 67 % of failure; a held 10° at max-Q breaks the fairing joint (not the interstage — its honest sizing is driven by 4 g compression). Gauntlet 1✅ 2✅ 3✅ (262) 5✅. Open: the tower is shorter than the vehicle (art follow-up dispatched); delta review of T8 + T9 pending.
- 2026-11-20 — Delta review of T8 + T9: REQUEST CHANGES, no blockers or correctness bugs; 4 should-fix (support rule in two places, HUD load caution duplicates Core's design limit, design-compression margin has no single home, three untested mechanisms) + 9 nits → T10 `sprint2/t10-review-fixes` (engineer, opus, in progress).
- 2026-11-20 — T10 merged: all delta-review items fixed (one support rule in `IVehicleSupport`; HUD caution = Core's design limit, warning at 90 % of failure, tick on the LOAD bar; named sizing margin 1.5; pressure read-out; `AscentOutcome`; settings assets carry every field). Gauntlet 1✅ 2✅ 3✅ (326) 5✅; missions 4/4; in-game ascent unchanged. **Gate 4 closed** (two review passes, no correctness findings outstanding; the fix diff is covered by the Sprint 3 review). **Sprint 2 is built — gate 6 (Ben) open.**
