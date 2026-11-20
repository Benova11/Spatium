# Sprint 3 — Assembly (M3)

2026-11-20 → · **Goal:** the player builds a vehicle part by part in an assembly hall, sees what it can do before
committing, saves it as a craft file, launches it, and can come back to change it.
**GM approval:** standing (2026-11-20). Specs: `docs/ux/2026-11-21-vehicle-assembly.md`,
`docs/specs/2026-11-21-reference-mission-and-catalogue.md`, ADR-0023.

## Goal and done-when (gate 6)

1. Open the stock LV-1 as a copy, change it (swap a tank, add a part), watch Δv / TWR / the checklist respond,
   save it, launch it, fly it, revert to assembly.
2. Build a vehicle from an empty hall with the catalogue: stack parts, engine clusters on a mount, radial symmetry.
3. Staging is editable and the checks catch the classic mistakes; a vehicle that cannot fly cannot be launched,
   and the reason is stated.
4. The stock lunar mission vehicle (LV-9 + spacecraft) loads, passes its checklist and reaches orbit under the
   ascent program.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Core + Meta: assembly model, staging, checklist, design analysis (reuses the flight code), craft files | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | as-built deviations in the UX spec's note; reference load cases and target legs await an astrodynamicist check |
| T2 | Engine: entry and assembly scenes, flow with session requests, hall, camera, placement, craft storage on disk | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | captures `assembly_empty/lv1/edit/entry`; never driven by a real mouse or keyboard; hall lighting is a first pass |
| T3 | UI: assembly screen per the UX spec, entry screen, flight menu (Esc) with revert to assembly | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | captures `assembly_ui`, `entry_ui`, `flight_menu`; read-outs equal Core's analysis; never driven by a real mouse or keyboard; no thumbnails, no loads/symmetry overlays, no autosave |
| T4 | Art batch 2: 9 m launcher family, spacecraft, tall pad | engineer (opus) | merged | | 19 parts, all pass the validator; imported as addressable prefabs. Open for T5: capsule top node is Ø1.25 (no 2.5 m plane at the apex); stage 2 uses 7 of the mount's 34 engine nodes (inner 4 + 3 of the 12-ring); `adapter_payload_3m7` top is 2.5 m but the spec stacks a 3.7 m decoupler on it; tower roof 198 m; the 9 m pad set is imported but not on the site until a vehicle selects its pad |
| T5 | Catalogue data for the batch-2 parts, a pad per vehicle, per-vehicle ascent programs, stock LV-9 + lunar stack, its ascent | engineer (opus) | merged | 1✅2✅3✅5✅4⏳ | LV-9: 81 parts, 6,375 t, T/W 1.32, 169.5 m; in game 201.3 × 200.0 km at T+411 s with the third stage full (175.9 t vs 130.8 t needed for TLI). Insertion window is narrow (kick 3–4° only) — guidance task in Sprint 4. Fixed a real bug: the vehicle's state point did not follow the centre of mass as propellant drained |
| T6 | Reviews and their fixes, gauntlet, status | producer + engineers (opus) | gate 6 | 1✅2✅3✅4✅5✅6⏳ | two gate-4 passes; fixes in T6, T7, T8; gauntlet 381 tests, 9 guards, 12 sim guards |

## Decisions taken by the producer under the standing approval (GM may overturn)

- The UX spec's §15 recommendations (adapters required between diameters, 300-part limit, TWR < 1 blocks launch…).
- Stock vehicles ship read-only and open as copies; craft files store attachments by node, not positions.

## Log

- 2026-11-20 — Planned; T1, T2 dispatched; T4 already running.
- 2026-11-20 — From the Sprint 2 physics review, for T5: 9 m parts need authored structural limits (default rule breaks LV-9 at ignition); the 9 → 3.7 m adapter uses the frustum aero shape (T9); LV-9 needs its own ascent program.
- 2026-11-20 — T4 merged and imported. The importer put both pad sets on one site; the current facility is limited to the 3.7 m set until T5.
- 2026-11-20 — T1 and T2 merged (three assembly tests fixed against the Sprint 2 physics; the 1.2 % load mismatch was base drag at the plume). Gauntlet on the merge 1✅ 2✅ 3✅ (318) 5✅; assembly, pad and ascent captures pass. LV-1 tower raised to 85 m (`sprint3/art-pad-lv1-tall`). T3 and T5 dispatched.
- 2026-11-20 — Gate-4 review of T1 + T2: REQUEST CHANGES — 3 blockers (a corrupt craft file breaks the library; roll is a second undo step and ignored on re-attach; the preview runs a different operation than the click), 13 should-fix (launch with blockers via the key, thread-safety claims, craft delete glob, unvalidated tweakables, stage conditions shifting, burnout computed twice, analysis and geometry cost, flow stuck after a dropped move…), 14 nits → T6 fix branch dispatched.
- 2026-11-20 — T6 fix branch merged: all 30 review items except the craft-library wiring (T3's). Not additive: `IPlacementPreview.Preview(design, DesignPlacement)`, flow moves return `UniTask<bool>`, `Launch()` returns `LaunchVerdict`; T3 and T5 told to merge `development`. Known gap: Alt+click (one engine) can commit less than the preview showed. Gauntlet 1✅ 2✅ 3✅ (341) 5✅; `assembly_edit` passes.
- 2026-11-20 — T3 merged. Producer findings on the first screens → T7 (after T5): the stock LV-1 shows false cautions — "923 m/s short of LEO" (the 9,400 m/s ascent requirement is compared with sea-level-configured Δv although the vehicle flies to orbit) and three connections "over limit at S1 burnout" (the burnout load case ignores the 4 g acceleration limit the program flies); "thrust line misses the CoM by 180 deg" with no engines; LV-1's boosters are not a symmetry group after conversion; `ILaunchReadiness` re-runs the analysis; Alt+click preview; hall walls blow out near the light strips.
- 2026-11-20 — T5 merged; gauntlet 1✅ 2✅ 3✅ (360) 5✅; LV-9 and LV-1 both reach orbit in the game. Carried to Sprint 4: linear-tangent/PEG guidance with a coast and a program that stops staging at the payload; modules for legs, solar wings, antenna, RCS, heat shield, parachutes. Look debts: appendages are authored deployed and poke through the shroud; a stack above the hall's roof is an unlit silhouette; the 9 m tanks read very dark on the pad.
- 2026-11-20 — Gate-4 pass 2 (T3 + T5 + T6 + S2-T10): REQUEST CHANGES — first-pass findings all fixed; 1 blocker (the state-point shift with the centre of mass does not correct velocity on a rotating vehicle), 11 should-fix (hall keys act under modals, busy refusal read as success, synchronous craft I/O, tweak preview ≠ commit, lost pointer capture, overlay redraw every frame…), 10 nits → `sprint3/t8-review-fixes` (engineer, opus). In flight alongside: T7 `sprint3/t7-assembly-truth` (false cautions, symmetry groups on conversion, hall lighting, stowed appendages). Sprint 4 design started: astrodynamics brief and UX spec for planning and landing.
- 2026-11-20 — T8 merged: review pass 2 fixed (state point re-centred with velocity in one Core service; modal input gate; craft session Busy + async listing; tweak preview on the commit rule; lost pointer capture; overlay redraw on change; kick rule in Core). Flown results after the physics fix: LV-1 201.3 × 199.6 km (unchanged margin), LV-9 200.0 × 199.5 km (margin 45.1 t) — nothing retuned. None of the interactive fixes has been exercised by a real pointer or keyboard.
- 2026-11-20 — T7 merged (after merging `development` into it): stock LV-1 shows margin +106 m/s and no cautions; LV-9 none (third-stage sizing raised, flown peaks ≤ 69.6 % of failure); symmetry groups on conversion; open-roof sky lighting; legs and antenna stowed. Gauntlet 1✅ 2✅ (9) 3✅ (381) 5✅; assembly, LV-9 pad and LV-1 ascent scenarios pass. **Sprint 3 is built — gate 6 (Ben) open.** Debts carried: folded solar wings reach r ≈ 3.7 m, 1.1 m outside the 2.6 m shroud (art); the vehicle read-out's max diameter counts stowed appendages (17.1 m on LV-9); hall walls still bright near the strips; nothing driven by a real mouse or keyboard; no thumbnails, loads/symmetry overlays, keyboard staging, autosave.
