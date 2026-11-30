# Sprint 8 — Year one on screen     (2026-11-29 → )

Goal: **the GM can sit down and play year one from the Board to the Record** — take jobs, change a rocket on the
sheet, Prove it, give a first flight its go and watch it, let routes fly themselves, and see the rival act — on the
real simulation's numbers. Plain screens are fine; the look is Sprint 9. Direction: ADR-0025; screens:
`docs/ux/2026-11-29-year-one.md`; foundations: Sprint 7.

## Done-when

1. From the main menu, **New company** opens the Board; Enter runs time to the next stop; a whole year plays to the
   Record without the editor's help, and saves and loads at any stop.
2. Every payload, reserve and price the company shows comes from a stored proof of the design (Sprint 7's Prove),
   never from the paper stand-in.
3. A first flight is flown live by the trimmed program and can be watched; a route flight resolves without a scene.
4. What was launched is on the Board's map all year (asset records).
5. Gate 6: the GM plays a year. Measured against the concept's bar — ten or more choices he hesitates over in half an
   hour, he chooses to watch the second and third first flights, he opens the design desk unprompted, he asks for
   another year. Telemetry (JSONL) records stops, choices and time on each screen.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Proofs in company state: a proof record per design, made off the main thread when a block is committed; the company's performance contract reads the record (gate-4 S5; rename one `IFlightProof`); `AscentOutcome` carries the final state vector; a lighter-payload retry and honest wording for a near miss | engineer | merged | 1✅2✅3✅5✅ | `sprint8/t1-proof-records`; pure + Gameplay adapter (`FlightSheet` → `RocketSheet` → Prove) |
| T2 | The year on real numbers: scenario from ScriptableObjects (rocket, engines, jobs, rival) with LV-1-class masses and prices; site 28.5° N; about 12 stops in the golden year; a late-year prize; paper quirks fixed (engine swap takes time, the rival cannot take what it cannot carry) | engineer | merged | 1✅2✅3✅5✅ | `sprint8/t2-year-on-real-numbers` merged; strategy bots re-run; three strategies within a band, none dominant |
| T3 | Composition and saves: a company lifetime scope from `CompanyRig`, company and asset-registry save sections, flow state Menu → Board ↔ Design ↔ Watch → Record | engineer | merged | 1✅2✅3✅(981)5✅ | editor work — serial |
| T4 | Screens I: Board (map, assets, calendar strip, news wire, stops) and Jobs + Manifest; with it the Record screen (from T5) | engineer | in progress | | UI Toolkit; passive views over the read models |
| T5 | Screens II: Design desk (sheet, the engineer's three proposals, instant estimate, Prove with its rehearsal stream) and Record | engineer | merged | 1✅2✅3✅(992)5✅ | desk done; Record screen and the hall's own estimate not done |
| T6 | Watch: a first flight from the Board — the launch scene flown by `VehicleAscentProgram.Trimmed`, director camera, webcast strip with the margins; sized parts mapped to art by template | engineer | merged | 1✅2✅3✅(995)5✅ 4→T10 | gate 4: changes required → T10. No Cinemachine (seven posed shots); a shortfall ends at staging on the guidance's verdict |
| T7 | Playtest telemetry and the GM's playtest sheet | ux | todo | | |
| T9 | Second gate-4 fixes on `Core/Sheets` and `Core/OrbitalAssets` (review of 2026-11-29, second half) | engineer | merged | 1✅2✅3✅5✅ | `sprint8/t9-gate4-fixes-2`; the fairing-load note left (it flips #29 and moves every recorded number — its own task) |
| T10 | Gate-4 fixes for the screens (review of 2026-11-30 on T3, T5, T6): Watch blockers B-1, B-2 and Filing/unload; proof cancel, Undo, autosave; rebuilds per rehearsal; `IBoardView` | engineer | merged | 1✅2✅3✅(1000)5✅ | `sprint8/t10-gate4-screens` |
| T8 | Gate 4, UX gate against the 23 acceptance checks, gauntlet, the GM's year | reviewer / ux / producer | todo | | |

Order: T1 and T2 off-editor in parallel first; T3 next (everything on screen stands on it); T4 and T5 share the
editor in turns; T6 last. T7 any time.

## Risks

- **Prove time.** 30–80 s on a loaded machine against a target of seconds. Measure on a quiet one in T1; if it stays
  above about 15 s, shrink the grid around the estimate's seed and show the rehearsal as it runs.
- **The estimate off its calibration** (polar, other altitudes): the desk shows the estimate as provisional and the
  proof as the fact.
- **Too much for one sprint.** If it is, T6 slips to Sprint 9 and first flights resolve with a map view and the
  webcast strip only; the year is still playable.

## Decisions needed from the GM

Recommendations the producer adopts unless overturned (T2): `year-one-real` is the prototype's year; bankruptcy
for sensible play stays rare (1–8 %) so that "cash for two failures" holds; the second engine line (Halcyon) does not
pay back inside year one as tuned — it gets one job only it can reach, or becomes the year-two hook (decide at the
playtest). At the playtest: whether the year is worth another (the concept's fallback is challenge flights with
a light company).

## Log

- 2026-11-29 — Drafted by the producer while Sprint 7's fix batch finishes.
- 2026-11-29 — Opened: Sprint 7's gauntlet is green on the whole sprint (920 tests). T1 and T2 dispatched off-editor.
- 2026-11-29 — T2 merged: `RealYearOneScenario`. Wren is 400 t (Torch ×9 on 38 m, Torch ×1 on 6 m) — the smallest design with a useful payload, not the ~206 t first assumed; proven 11.44 t to low orbit and 8.58 t polar by flying. Money is the paper's ×6 (start 120 M, 42.7 M a flight). Refits take 1–2 months; the rival takes only what it can carry; stops per year 9–13; the Aurora prize (3.6 t to high orbit, 96 M, July–December) needs both a stretch and a better upper engine. 200 seeds × 6 strategies: engineering-led 239 M, cautious 195, bold 167, network 162, passive 114, new-engine-line 87; rival share 21–30 %. Not from the simulation yet: high orbit (arithmetic on a transfer burn; no coast-and-restart proof), the Halcyon engine (an invented variant), flight-to-flight variation. T9 dispatched for the second review's fixes.
- 2026-11-29 — T1 merged: `CompanyState.Proofs` (a `DesignProof` per sheet and destination; `RequestProof` / `AcceptProof` commands, so the company never flies and the log replays bit for bit); the company's port is now `IFlightEstimator` and rules and readers take `IDesignPerformance`, whose rows say which basis a number has (awaited, estimate, proven, refused, stale). Rule: jobs and the Manifest work on the estimate; a first flight gets its go only on a proof; a refused design does not fly there. Adapter in `Gameplay/Company` (`SheetMapping`, `SheetFlightEstimator`, `IProofFlights`, `ProofService` — compiled, never run). Core: `AscentOutcome.End`, near-miss retry and wording, a search from the fitted seed (same program and payload as the whole grid on three designs with half the flights). Prove time on a loaded machine: 11–48 s; a quiet-machine figure is still owed. For T3: supply `SheetMappingSettings`, `FlightVariationSettings`, the seeded trim settings, `Spatium.Company` in App's references, and call `ProvePending` after a new game, a load and a commit; decide in the rules doc that flight adapters live in Gameplay.
- 2026-11-30 — T9 merged (design-keyed part ids, builder split to 104 lines, one sizing margin, one lift-off thrust-to-weight rule, batched surface positions; no recorded number moved). Gauntlet on T1+T2+T9: compile clean, guards 12/12, tests 969/969, simulation guards 17/17; gate 4 running. Prove time with no engineers running (Debug build, 15 threads, load 8): searched from the seed 10.6 / 18.5 / 33.9 s for a 9 m, a two-stage and a three-stage design (whole grid 16 / 29 / 41 s), same payload. Accepted for the prototype: the desk shows the rehearsals as they fly. T3 dispatched.
- 2026-11-30 — Gate 4 on T1, T2, T9: approve with nits (`docs/archive/reviews/2026-11-30-sprint-8-gate4.md`); S1–S5 and S7 given to T3. T3 merged: `CompanyLifetimeScope` and three installers with the real flight side, company saves (their own kind, one autosaved slot), root flow Entry ⇄ Company and Board ⇄ Design ⇄ Watch → Record (the last three placeholders), a thin Board (`UI/Company`), scene `Scenes/Company`. In the app a new company's rocket is proven by flying (11.50 t low orbit, 8.56 t polar; 28 flights each, about 50 s for both in the batch editor); sign → Manifest → being proven → go → result → Enter to the next stop → save → Continue all run. Gauntlet on the branch: 981 tests. Captures: `docs/captures/2026-11-30-sprint8-t3-board/`. Open: frames of 15–30 ms when a proof is accepted and unexplained 330 ms frames (signing? the capture's read-back?); decline is not a command; a flight's result is a presenter-side halt; the calendar strip overprints; Enter is instant; nothing writes orbital asset records yet; a flight save named `company` would collide with the company slot; review S6, S8, S9 remain.
- 2026-11-30 — T5 merged: the Design desk (`Gameplay/Company/Desk`, `UI/Company/DesignDesk*`): sheet steppers and engine chips, a to-scale silhouette with the built block ghosted, what the draft carries per destination against the built block and Kestrel, open jobs on the draft, the engineer's three proposals, Prove with a row per rehearsal and a report, Build Block N. In the capture run a 48 m stretch proves 14.2 t to low orbit (estimate 14.5) and 10.8 t polar (11.6); Block 2 costs 10.8 M and four weeks. A sheet change costs ≤ 2.2 ms on the main thread (readings on the desk's own thread); frames while proving: median 2.1 ms, max 28 ms; T3's 330 ms frames did not reproduce (probably the capture's read-back). Review S6, S8, S9 done — `ModelId` is now a short hash, so existing proof records are re-proven on load. Gauntlet on the branch: 992 tests. Captures: `docs/captures/2026-11-30-sprint8-t5-design-desk/`. Not done: the Record screen, arrow-key steppers, tooltips, teaching cues, telemetry, Qualify never pressed in a run. Player rebuilt for the GM; T6 dispatched.
- 2026-11-30 — T6 merged: Watch. The record watched is the go applied to a copy of the year; `WatchPlanner` flies the vehicle headlessly and moves one factor on specific impulse (0.92–1.08) until the Δv left at orbit is the company's drawn figure; a part failure is every engine out at the beat (`PropulsionLossPlan`, Core); the registry is written from the record. Seen in the capture run: the opening flight (Relay-1, 200 × 200 km, 2973 m/s to spare), a scripted shortfall (35 m/s) and a scripted failure at max-q; `docs/captures/2026-11-30-sprint8-t6-watch/`. `FlightSucceeded` and `FirstAchieved` now stop a run (two golden fingerprints changed on purpose). Not delivered: Cinemachine, burn to depletion on a shortfall, ×8 playback (the warp limit is ×4). Not seen: a Manifest first flight in the scene, real keys, audio. Gauntlet on merged `development`: compile clean, guards 12/12, tests 995/995, simulation guards 17/17. Gate 4 on T3, T5 and T6: **changes required** (`docs/archive/reviews/2026-11-30-sprint-8-gate4-screens.md`) — a refused plan strands the player on Watch; the go is booked after the preview, so a proof landing in between changes the record; desk Cancel, Undo over proof commands, no autosave after proofs. T10 dispatched; the player is not rebuilt until it lands.
- 2026-11-30 — T10 merged: both reviews' blockers and should-fixes. The go is booked at Go (only the reveal and the registry write wait); a flight that cannot be planned concludes; `FlightRecord.Watched`/`Filed` set by commands, with `IWatchFiling` filing what the year still owes off-screen; `CommandSource.App` so Undo skips bookkeeping; the proof run lives on the service's life and `Withdraw` stops one flight; one autosave per run that accepted proofs; a rehearsal re-words one label instead of rebuilding the Board or the desk; `IBoardView`; `IBodyFrames.CarriedWithRotation` with a quarter-sidereal-day test. Two golden fingerprints moved (the two new fields only — checked by hiding them). Left: nits A-N2/3/4/6/7, tunables outside `WatchSettings`, `WatchPresenter` on the concrete view, a second company session's Watch load never exercised. Gauntlet on merged `development`: compile clean, guards 12/12, tests 1000/1000, simulation guards 17/17. Player rebuilt with Watch (not run by the producer). T4 dispatched with the Record screen.
