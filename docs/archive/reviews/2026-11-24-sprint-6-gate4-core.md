# Sprint 6 — gate 4, pure side (Core + Meta), 69432b82..ba7d5f09

Reviewer: unity-reviewer, 2026-11-24. Verdict: **changes required**, no blockers.

## Should-fix

- **S1 State hash is partial.** `Core/Simulation/UniverseStateHash.cs:7-74` hashes pose, situation, stage, tank/engine/
  capture/deployable modules and `vehicle.Systems` only. It misses `vehicle.Commands`, `vehicle.Program`, `Recovery`,
  thermal and other module states, `ReferenceBody`, `UniverseState.Mission`, `Checkpoints`, the flight plan; assumes
  captures ≤ 16 numbers (:52, :68; `VehicleSystems.cs:134`). `SaveFormatTests.cs:84` and the in-game per-leg hash can
  pass on a wrongly restored guidance memory. Fix: hash by the `IStateShape` walk (`Meta/Saves/Format/ContentHasher.cs`
  moved to Core, used by both).
- **S2 Warp parity for the systems never runs in the gauntlet.** `Tests/EditMode/Core/VehicleSystems/WarpParityTests.cs:17,23`
  and `Meta/Saves/SaveRoundTripMissionTests.cs:25` are LongRun-gated; `gauntlet.sh:59-62` deletes the request. Fix: a
  short default-suite variant (one LEO orbit, 1 s steps vs one jump, 1e-6 relative).
- **S3 Empty CO₂ warning list crashes.** `LifeSupportSettings.cs:22` accepts empty; `LifeSupportRule.cs:149` indexes
  `[Math.Min(1, Count-1)]`. "Impairment = second warning" is a magic index. Fix: validate, name the impairment level.
- **S4 Missing save fields do not get constructor defaults.** `StateFieldMap.cs:79-96` uses `GetUninitializedObject` for
  `TankModuleState`, `StoreModuleState`, `BatteryModuleState`, `DeployableModuleState`; `SaveFormat.cs:7-9` and
  `StateGraphReader.cs:15` promise the default. Fix: private parameterless constructors + a `StateGraphWalk` guard test.
- **S5 Segment cap ends a jump's systems advance silently.** `VehicleSystems.cs:47` exits at `MaxSegments` (4096) with
  `t < end`. Fix: fail loudly or scale the cap; guard test.
- **S6 Mission systems recorder.** `MissionSystemsRecorderPhase.cs:40-72`: `StepIndex % 50` assumes 0.02 s; reads UI read
  models (48 h forecast) inside the step; freezes at `EndTime`, so a `CrewLost` inside a rails jump leaves the summary at
  the last whole second before the jump. Fix: read the models directly, final reading at the end event.
- **S7 Warp-stop forecast recomputed every warped frame** (`RailsEvents.cs:28`, `VehicleSystems.cs:64`,
  `PowerReadouts.cs:86`). To measure; cache and invalidate on restore / rails boundary / input revision.

## Notes

- N1 Read paths write state: `AttitudeHoldRule.cs:50,77-83` (`SyncDeadBand` in `NextBreak`), `LifeSupportModel.cs:98-102`
  (`TryGetCabin` lazy init from a read-out).
- N2 `MechanismsRule.cs:23` out of the forecast: a wing stow during warp is missed by that jump's stop forecast.
- N3 Save `object` slots resolve any `Spatium.*` type (`StateTypeNames.cs:187-205`, `FlightSaveCodec.cs:279`) — allowlist.
- N4 `FlightLoader.cs:86-90` in-memory load skips the `_loading` guard.
- N5 AU in `PowerSettings.cs:12,27,33` (→ `PhysicalConstants`); inline 3600 s `PadLaunchWindow.cs:56`; `CheckpointRules.BurnLead`.
- N6 A split-off piece starts with the bus up regardless of charge (`VehicleState.cs:101`, `PowerRule.cs:47-55`).
- N7 Hold draws merge by propulsion reference only (`AttitudeHoldRule.cs:149-166`) — `RcsEmpty`/`RcsLow` can be late.
- N8 `AttitudePropellantTests.cs:40` bound is a 9× range.
- N9 `ControlInput` has 24 constructor parameters.

## Checked and fine

Core purity and determinism; closed-form rules shared by step and jump; forecast capture/restore; analytic tests;
bit-exact doubles; shared references and cycles in the save graph; load order and version refusal; save threading;
checkpoint memory in `UniverseState`; one `StateShape`; Sun-behind pass rule bisection; Null Objects and the event table.
