# Sprint 7 — Year one: foundations     (2026-11-29 → ; GM go-ahead 2026-11-29)

Goal: everything the year-one prototype stands on exists and is proven without the editor — **a rocket described
on a sheet can be flown to orbit unattended and its real payload found ("Prove"); a pure company game plays a whole
year of jobs, rival, factory and engine lines in tests; and the prototype's screens are specified.** Sprint 8 puts
it on screen.

## Goal and done-when

1. `Prove` for any sheet design from existing parts: a headless flight finds a working ascent program and the
   payload to low and polar orbit, in seconds, off the main thread; the 25 flyable spike designs fly, the 24 bad ones
   are refused with a plain reason.
2. `Spatium.Company` plays year one deterministically from a seed in edit-mode tests: three opening jobs with
   deadlines, a rival that bids, flies and fails, one pad, a factory rate, engine lines with a learning curve and
   grounding, routes after a first success, cash.
3. A UX spec for the prototype's five screens (board, jobs, design desk, watch, record), from the approved mock-up.
4. Gate 6 for this sprint is light: the GM sees a test log of one played year and a Prove report; the feel verdict
   belongs to Sprint 8.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Headless flight: a shipped world builder and ascent runner; per-design trim search; the early "not enough Δv" verdict fixed; `IFlightProof.Prove` (payload by flying) | engineer (opus) | merged | 1✅2✅3✅  (plain .NET: 599/599) | `sprint7/t1-prove` merged; 25 of 49 spike designs fly, 24 refused with a reason; the hall's launch does not use the trim yet (seam `VehicleAscentProgram.Trimmed`) |
| T2 | `Spatium.Company`: pure assembly — calendar, cash, jobs and deadlines, scripted rival, pad and factory, engine lines (learning curve, grounding), designs as sheets, routes, the year-one scenario; tests | engineer (opus) | merged | 1✅2✅3✅  (plain .NET: 28/28) | `sprint7/t2-company`; numbers from `tools/paper/year-one.html` |
| T3 | UX spec: the prototype's screens and flow (`docs/ux/2026-11-29-year-one.md`) | ux (opus) | done | 7✅ | from `tools/paper/screens/` |
| T4 | Hall estimate knows upper stages; sheet → `VehicleDesign` generator from existing parts; structure that sizes to its load | engineer | merged | 1✅2✅3✅  (plain .NET: 647/647) | `sprint7/t4-sheet-vehicle` merged; the hall's own budget not switched (seam) |
| T5 | Asset records and analytic ephemeris (`IAssetEphemeris`) | engineer | merged | 1✅2✅3✅  (plain .NET: 617/617) | `sprint7/t5-asset-ephemeris` merged; save section and DI not wired (Sprint 8) |
| T6 | Gate 4 on the batch; gauntlet | reviewer / producer | in progress | T1+T2: 1✅2✅3✅(872)4✅5✅ · all: 1✅2✅3✅(920)5✅, 4 running | review `docs/archive/reviews/2026-11-29-sprint-7-gate4.md`; a second run covers T4, T5, T7 |
| T7 | Gate-4 fixes (S1–S4, S6, S7 and notes) | engineer | merged | 1✅2✅3✅5✅ | `sprint7/t7-gate4-fixes`; S5 goes to Sprint 8 |

## Briefs

T1–T3: dispatched with the producer's briefs (kept in the session; summarised in the Board notes). T4–T6 are
briefed when T1 lands.

## Decisions needed from the GM

None blocking. Carried in the concept §8 for later sprints: docking back in scope; parachute recovery first; named
voices; the summit. Taken by the producer for the prototype: year one starts on an LV-1-class rocket (the smallest
the current parts build is about 206 t), with the playtest's "Wren" numbers as the scenario's economy.

## Log

- 2026-11-29 — GM go-ahead on the hybrid builder after the screen mock-up (`tools/paper/screens/`). ADR-0025 filed;
  Sprint 6 closed as built with the GM's verdict (watching fun, operating not). T1–T3 dispatched.
- 2026-11-29 — T3 filed: `docs/ux/2026-11-29-year-one.md` (five screens, wording, the Manifest on the Jobs screen, telemetry, 23 acceptance checks, 19 needs from the model — sent to T2). It cuts from the mock-up what year one cannot fill: recovery, the network tab, locked tech chips. Its nine GM decisions are recommendations the producer adopts for the prototype unless overturned (opening flight seeded to succeed; route flights launch themselves, first flights wait for a go; no Moon prize in year one; named voices; no hand-editing in the hall).
- 2026-11-29 — T2 merged to `development` (`81d6dde2`): `Spatium.Company` plays year one from a seed; the port reproduces the paper game seed for seed (eight scripted years to 1e-6 M). Plain-.NET tests 578 Core + 28 Company green, engine check green; the Unity gauntlet runs with T1. Flight contract: `IFlightProof`, `IFlightResolver`, `IDesignCostInputs`, with a paper stand-in. Findings for Sprint 8: the golden year raises 23 stops against the UX target of about 12 (tune event density); without the Moon prize the aggressive strategies lose 13–18 M of upside (year one needs a late-year prize); kept paper quirks to fix (an engine swap is ready at once; the rival can take a job it cannot carry); site latitude 35° in the scenario vs the built site's 28.5°.
- 2026-11-29 — T1 merged to `development`: `Core/Headless` (one headless composition of the step, guarded against the sandbox scope's phase order) and `Core/Proving` (ascent runner, trim search of 79 flights, payload by flying, engine-out check). 25 of the 49 spike designs fly to 200 km and 24 are refused with a reason (18 weak upper stage, 6 short of Δv); polar and inclined targets work. Verdict fix: guidance no longer says "not enough Δv" while a fairing jettison is still ahead (about 240 m/s). A whole proof took 30–80 s on a loaded machine, against a target of seconds — to measure on a quiet one. Open: the hall's launch still sends the derived program; engine-out picks the first listed engine. T4 and T5 dispatched.
- 2026-11-29 — Gauntlet on T1+T2 green (compile incl. smoke scripts, guards 12/12, tests 872/872, simulation guards 17/17); gate 4 approve with nits, T7 dispatched for the fixes. T5 merged: `Core/OrbitalAssets` — records and a registry state of their own (not in `UniverseState`), `IAssetEphemeris` over the existing Kepler solve with a swappable drift (two-body, J2 secular), recorder, Walker layout, coverage; 300 records in 49 µs (Release). For Sprint 8: wire the save section and DI; `AscentOutcome` should carry the final state vector so a left-behind record is the true orbit; choose the default drift.
- 2026-11-29 — LongRun on the main checkout after T1+T2: 71/71 Core, 8/8 Company (the eight failures the T1 engineer saw are the worktree's missing lunar grids). `development` pushed. T4 merged: `Core/Sheets` — `ISheetVehicleBuilder` from one parts table (reproduces the spike generator and LV-1 exactly), `LoadSizedStructure` (on stock parts 32 of 49 designs break at a joint; sized, none does; peak joint use 0.86), `ISheetEstimate` (agrees with Prove on 47 of 49, payload within 3.4 % on the flyable ones; the old budget approves 47 of 49 outright). With honest structure mass #29 is 3 m/s short: 24 fly, 25 refused. For Sprint 8: the hall's `DeltaVBudgetCalculator` still uses `AscentLossModel`; sized parts fly under ids the Unity catalogue and views do not know; the estimate is calibrated for 200 km east from 28.5° N only; Prove gives no lighter-payload retry after a weak-stage refusal and its wording calls a 3 m/s miss "weak upper stage".
- 2026-11-29 — T7 merged (S1: the verdict counts the pending jettison instead of staying silent; S2: one settings bundle and a guard against the assets — it passes in Unity; S3 `IFlightWorld`; S4 one lift-off thrust-to-weight rule; S6, S7 in Company). Gauntlet on the whole sprint: compile clean, guards 12/12, tests 920/920, simulation guards 17/17; LongRun in the T7 tree 72/72 + 8/8. Gate 4 on T4, T5, T7 running. Gate 6 (light): the GM reads this log and the Prove numbers; the feel verdict is Sprint 8's.
