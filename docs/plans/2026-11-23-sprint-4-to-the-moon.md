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
| T1 | Core: ascent guidance (explicit insertion across stages, g-limit, cut-off freeze), `SensedDeltaV`, payload marker, flight programs as strategies | engineer (opus) | merged | 1✅2✅3✅5✅4✅ | LV-9 reaches orbit for kicks 2.0–4.5° (was 3–4°) and never stages past the marker; LV-1 window 5–8°, 1.19 t left. **Not built:** the perigee-insertion mode (free-radius target does not converge) — cut per the plan's cut order; auto-staging does not propose the marker; new outcomes not worded on the HUD |
| T2 | Core: manoeuvre nodes, multi-patch prediction with events, encounter read-outs, target model, burn arithmetic, rails floor by latitude band | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | brief's reference values asserted (free return 3,158.7 m/s, SOI times, burn 578.9 s / lead 352.1 s); prediction 0.76 ms cold, 0.21 ms dragging, no allocation; not built: pre-SOI warp step-down; settings not yet on an asset |
| T3 | Core: lunar terrain (LOLA height data, C1 interpolation, normals, band maxima) and per-leg contact (friction, tip-over, Landed hold, touchdown report), leg module, surface read-outs | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | brief's leg-drop numbers met (0.407 m, 112.5 kN, 0.117 m); friction is a stick-spring (the brief's law crept on slopes); legs do not break (overload → hard landing); terrain decodes on the thread pool; rails margin set to the brief's 2 km |
| T4 | Core: flight computer — EXEC (in-step cut-off, energy cut-off, waits for the player to stage), DESCENT (braking → approach → terminal, redesignation), saved program state, epoch-anchored coasting, landing-site targets, payload marker proposal, guidance guards; `G` wiring | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | in game: TLI by EXEC then a 6.9 m/s MCC → periselene 110.4 km; descent lands 30 m from the site at 1.00 m/s, Sun 11°. **Over budget:** landing 2,158–2,190 m/s vs the brief's 2,000 (the ZEM/ZEV braking profile climbs and throttles down) → T10. STAGE status shows an energy-equivalent Δv that reads high before a large burn |
| T5 | Engine + UI: map planning (target, node gizmo, patches in the focused body's frame, encounter read-outs, node panel), burn line, MNV hold, warp to event | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | in game: free return planned through commands — 3,160.4 m/s, periselene 110.0 km, return perigee 50.9 km, burn 580 s, lead 353 s; `;` stops 0.00 s past the SOI change. Not built: Execute button (EXEC), pins, phase arc, hints; flight keys still reach the vehicle while typing in a node field; never driven by a real mouse or keyboard |
| T6 | Engine + UI: program selector and PROGRAM block, EXEC burn HUD and Execute, surface column, STOP gauge, cross-pointer, leg glyphs, redesignation, touchdown messages, landing-site card, ground camera and DOWN look | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | flown end to end in `exec_tli`/`descent` captures. Not built: hints, site picking by clicking the surface, footprint on the map, terrain impact/stop markers. Core gaps → T10 follow-up: impact speed, tilt and surface heading derived UI-side; STOP is not applicable through the whole powered descent; `ProgramReport` Value1/Value2 doc mismatch. Never driven by a real mouse or keyboard |
| T7 | Look: the Moon from orbit and on the surface (ADR-0024) | engineer (opus) | merged (3 passes) | 1✅2✅3✅5✅ | pass 3: terrain self-shadowing from the height field, SLDEM2015 ±6° band at 474 m (+35 MB), airless Sun with tight glare, violet vacuum plume, dust sheets, steady exposure through the descent (mean 10.9 ms, max 16.9 ms). Look debts: orbit shadow edges polygonal on coarse patches, the data band's edge visible looking far north/south, site marker low-contrast on bright regolith, capture camera's off-axis sky distortion |
| T8 | Reviews pass 2 (unity-reviewer, astrodynamicist), end-to-end mission Earth → lunar landing (LongRun + in-game scenario), gauntlet, status | producer + engineer | in progress | | `sprint4/t8-end-to-end` |
| T10 | Core physics honesty: constant-thrust braking with predicted PDI, free return tied to the entry corridor, ascent plane from the site, stage-2 kick window, ascent loss model with a weak-stage caution, compliant tip angle, staged terrain commit, design §8 statements | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | landing 2,034 m/s from PDI (was 2,158), 3.99 t left; inclination 28.50°; LV-9 stage-2 margin 106 m/s (stock) / 129 m/s (hall copy). Open: LV-9 breaks up at kicks 4.1–4.3° (authored 3.8°); `DescentProgram` is 735 lines; STOP read-out still vertical-only |
| T9 | Engine-side review fixes: gated input while typing, modal pointer gate, read-model prediction cost, terrain loading on reach with a failure path, LOLA fetch hardening, stack diameter rule, ascent outcome wording | engineer (opus) | merged | 1✅2✅3✅5✅ | drag frame 0.78 → 0.37 ms; LV-9 diameter reads 9.95 m. Open from its own reviewer pass: terrain arrival timing depends on load speed, not simulation state (→ T10); node anchors still built engine-side (→ after T4); real keyboard focus order unverified |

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
- 2026-11-20 — T1 and T3 merged (T3 after merging `development` into it); art `sprint4/art-wing-stow` merged (wings, antenna, legs stow within r 2.5 m; stow check in the Blender gate). Gauntlet 1✅ 2✅ (9) 3✅ (450) 5✅. In game: LV-1 201.0 × 200.0 km, 1.19 t left; LV-9 200.4 × 200.0 km at T+407 s, third stage and spacecraft untouched. T4 and T7 dispatched; T5 in flight.
- 2026-11-20 — T5 merged; gauntlet 1✅ 2✅ (9) 3✅ (460) 5✅; `plan_tli`, `plan_soi` and the LV-1 ascent pass. Gate-4 review and the astrodynamicist's review of T1–T3 + T5 dispatched. Next after T4: T6 (program selector, EXEC/DESCENT UI, landing instruments, leg views, remaining-Δv marker from `SensedDeltaV`).
- 2026-11-20 — Gate-4 pass 1 on T1–T3 + T5: REQUEST CHANGES — 1 blocker (session and flight keys act while typing in a node field: `.` warps, Esc pauses), 12 should-fix, 9 nits; previous pass's findings confirmed fixed. Core items (program and contact history as saved state, Landed↔Flying hysteresis, EXEC owning remaining Δv, one warp-stop rule, plan invariants, guidance constants) added to T4; engine items → T9.
- 2026-11-20 — Astrodynamicist's review of T1–T3: no sign errors or wrong closed forms; the three guidance deviations are correct (the brief was wrong on φ̇ and on the perigee-mode design). Must-fix: TLI by EXEC needs a planned mid-course correction (fixed-vector burn puts periselene ~1,300 km off) and an energy-equivalent Δv-to-go; silent guidance failure on weak upper stages; the LV-9 window on stage 2 alone is 3.0–4.0° (the edges borrow from stage 3); free-return flag also counts skip-outs and impacts; stop height ignores mass loss. Items bearing on the programs → T4; the rest → T10. Producer decisions: spring legs stay for M4 (crushable struts deferred, stated in design §8); kick-window acceptance is stage 2 only.
- 2026-11-21 — T9 merged; gauntlet 1✅ 2✅ (9) 3✅ (470) 5✅; `plan_soi` and the LV-1 ascent pass. On the T4 merge: delete the engine-side `ManoeuvreNodeStates` and sensed-Δv baseline; `AscentOutcome` is renamed there.
- 2026-11-21 — T7 merged; gauntlet 1✅ 2✅ (9) 3✅ (477) 5✅; Moon scenarios and the Earth-side pad/ascent scenarios pass. T4 (programs) passes its missions in .NET (TLI by EXEC: residual 1.8 mm/s, loss 62.4 m/s, post-MCC periselene 110.9 km; landing 27.5 m from the site at 1.00 m/s, but 2,158 m/s vs 2,000) — sent back to merge `development`, verify in Unity, wire `G`, add `exec_tli`/`descent` scenarios and improve braking.
- 2026-11-21 — T4 merged after its engineer merged `development` and verified in Unity; gauntlet 1✅ 2✅ (9) 3✅ (494) 5✅; `descent`, `exec_tli`, the LV-1 ascent and `moon_surface` pass on development. Three bugs found by the captures and fixed there (SPACE from the HUD disengaged EXEC; EXEC lit 72 s late after drifting on rails; an engage sent with warp ×1000 never acted). Next: T10 (physics honesty + braking law), T6 (program selector, EXEC/DESCENT UI, landing instruments), T7b (Moon look, in flight), second review pass.
- 2026-11-21 — T7b merged; gauntlet 1✅ 2✅ (9) 3✅ (495) 5✅; Moon scenarios, the Earth pad and the real descent pass. T6 (flight-computer and landing UI) and T10 (physics honesty, braking law) in flight.
- 2026-11-21 — T6 merged; gauntlet 1✅ 2✅ (9) 3✅ (507) 5✅; the descent lands with the instruments up. Look notes passed to T7c: a broad white wash across the sky with the low Sun in frame (bloom/glare far too wide for an airless sky), the lander's vacuum plume reads as a bulbous orange flame, exposure differs between 15 km and the surface.
- 2026-11-21 — T10 merged; gauntlet 1✅ 2✅ (9) 3✅ (524) 5✅; in game the descent lands at 1.00 m/s with 30.71 t on the surface (29.49 t before the braking change). Review pass 2 and the end-to-end mission dispatched; T7c (Moon look, pass 3) in flight.
- 2026-11-21 — Gate-4 pass 2: REQUEST CHANGES — first-pass findings fixed (two partly). 1 blocker (re-engaging DESCENT after a take-over restarts at ARMED: engine off in a hover, or a climb back to the high gate), 13 should-fix (redesignation reach not enforced, trim counter reset on focus change, hand-flown Δv baseline still UI-side, sticky braking convergence, EXEC across an SOI change mid-burn, terrain commit blocked forever by landed debris, `DescentProgram` 744 lines, HUD deriving flight figures, inline numbers, shader generator picking the wrong HDRP), 9 nits → Core/UI to T11 `sprint4/t11-review-fixes` (engineer, opus, in progress); rendering items to T7c.
- 2026-11-21 — T7c merged; gauntlet 1✅ 2✅ (9) 3✅ (528) 5✅; the landing mission passes on the new terrain band; the Earth pad is unchanged. In flight: T11 (review pass 2 fixes), T8 (end-to-end mission).
