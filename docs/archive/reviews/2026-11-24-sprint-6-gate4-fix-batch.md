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

---

# Gate 4 on the last batch (T17, T18), 84c74f3e..70ec0536

**Verdict: approve with nits** — no blocker; S1–S4, S6 and the UX conditions C1, C2, N3, N4, N6 verified in the code.
The mass record audit found every mass change followed by a `Record` before any `AsBuilt` consumer in the step.

## Should-fix

- **SF1** After a load or restore while splashed down, the next line shows `stop: battery empty in …`
  (`Gameplay/Hud/NextEventLineModel.cs:67-69`, `EntryHudModel.cs:117,138`): "down after an entry" comes from an unsaved
  latch. Decide it from state (`Situation == Splashed`).
- **SF2** `next: drogue at 7.0 km` names a deploy that will not happen when the chutes are disarmed
  (`NextEventLineModel.cs:83`; `ParachutePhase.cs:98` deploys only when armed).
- **SF3** The failed-leave question can name an older save than the newest (`UI/Hud/FlightMenuPresenter.cs:323`:
  `TryGetNewest` skips named saves). Word it as what F9 loads, or scan all kinds.

## Notes

N1 a stale mass record makes every read recompute over all parts (stale at frame end on steps with ablation) — bounded;
a non-state memo would make it explicit · N2 Topology and Exposure are still lazy caches in state that a read can
rebuild between a break-up and the next step (`VehicleTopology.cs:17-28`, `StackShadowing.cs:75-84`) — the next step
cannot change, a hash taken in that window can · N3 `SeparationService.cs:130` and `PropulsionPhase.cs:64` use the
current centre of mass as the previous one (sub-millimetre per step; pre-existing) · N4 an Esc/Enter pressed on the
frame the leave question is asked answers STAY unseen (`FlightMenuPresenter.cs:120`) · N5 the gauntlet's smoke compile
still runs `ApplyPlayerSettings()`/`SaveAssets()` (`PlayerBuild.cs:63-65`) and reports a busy Unity slot as a compile
failure · N6 `LandingSources` 9 parameters, `PhaseAhead` 11 positional · N7 "a planned burn executing" decided in
`NextEventLineModel.cs:66`; `SystemsReadModel.cs:246` re-derives `ProgramStatus.IsRunning` · N8 `LandingAlerts.StopBelowCode = 0`.
