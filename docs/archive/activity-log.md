# Activity log archive

Entries moved out of `docs/PROJECT-STATUS.md` once they fall out of the current state of play. Newest first.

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
