# Sprint 6 — gate 4 on the fix batch (T7, T12–T16), 15897503..84c74f3e

Reviewer: unity-reviewer, 2026-11-24. **Verdict: approve with nits** — no blocker; every fix the batch claims is in
the code (Core S1–S6, N1, N3, N4; astrodynamics W1, W2; engine B1, S1–S4, S5a, S6, S9–S11; UX blockers 1–5 and
should-fixes 2–8, 10; T15).

## Should-fix

- **S1 Read paths still write the mass cache.** `Core/Vehicles/MassPropertiesCalculator.cs:34`,
  `Core/Flight/AttitudeHoldRule.cs:96`: `AsBuilt` returns `MassCache.Value` even when stale, so the stale value is
  state; any `IMassProperties.Get` between steps (the HUD's attitude-propellant read-out every 0.25 s) rewrites it. The
  hash, checkpoints and saves carry it, and `IntegrationPhase:58`, `ReferenceFrameHandoff:46`, `ContactPhase:101` can
  read it. T16's test reads only the power read-out. Fix: read every read-out each frame in that test; give "as built"
  its own field set by the phase that builds the state vector.
- **S2 The smoke build is never compiled by the gauntlet** (`App/Spatium.App.asmdef:11`, `#if SPATIUM_SMOKE` blocks,
  `Diagnostics/**`). Fix: `PlayerBuild -smoke -scriptsOnly` as a gauntlet compile step.
- **S3 Smoke watchdog builds its report on the timer thread** while the main thread writes the same lists
  (`Diagnostics/Smoke/SmokeWatchdog.cs:109`, `SmokeFlight.cs:399-428`) — on the run-limit path `smoke.json` can be lost.
  Fix: the main thread publishes a snapshot at each step.
- **S4 `StopTrajectory` says "cannot stop" when it ran out of steps** (`Core/Contact/StopTrajectory.cs:97,101,155`): the
  budget ignores the steering penalty; near-level flight at T/W ≤ ~1.02 needs more than 1000 steps → false red STOP.
  Fix: size the step from `Steer(...)`; report an exhausted budget as its own state.
- **S5 Rules in a Gameplay read model** (`Gameplay/Hud/Systems/SystemsReadModel.cs:201-297`): program → stowed phase,
  next plan node, the planned stowed span, the `"tli"` leg string, the capsule-alone estimator choice; an engaged
  ASCENT's phase end runs every remaining stage to burnout. Fix: a Core read-out the read model, alert and summary share.
- **S6 One number, two homes** (`Gameplay/Hud/HudSettings.cs:172` `_entryRelevanceLead`, `:67` `_entryPrepSeconds`, both 1800).

## Notes

`SystemsReadModel` 8 dependencies, `SystemsReadouts` 15 · `StowedCodeBase = 100` overloads `HudAlert.Code`
(`SystemsConditionAlerts.cs:67,106`) · `StopTrajectoryTests.cs:82` asserts the code's own 4230 m (assert
`HeightLost/Downrange == 33.1/953.7`) · the node panel can collapse to zero height at 130–150 % HUD scale
(`MapPlanningView.cs:195`) · the smoke handle injects the mutable `UniverseState` to hash it · `SaveText.cs:154` leave
prompt reads "the flight continues … Leave this flight without saving it?" · an invalid launch section keeps the
previous request · saves from before the batch may read ContentChanged (shared sub-objects now hashed by value) ·
`AssemblyCapture.cs:394` leaves the HUD `PanelSettings` clear values changed · `SurfaceReadouts.TryGet` runs the stop
integration uncached · `link.xml`: add ``List`1`` beside ``Dictionary`2`` to be explicit.

## Audited and fine

Every `Capture`/`Restore` pair of the systems forecast (systems memory, cabin, tanks, stores, batteries, mass cache);
its three callers; the pure read-outs; `StageStack`; checkpoint, swap and snapshot restores; `StopTrajectory.Steer`
closed form and fallback; the Diagnostics assembly's constraint, guard and DI; the merge resolutions.
