# Spatium — Simulation Architecture (the Core contracts)

- **Date:** 2026-11-20 · **Status:** v1, owned by the producer. Engineers build against this; change it here first.
- **Scope:** how the rules in `docs/architecture/spatium-architecture-rules.md` §11 become code for the first
  slice (game design §8–9). Decisions: ADRs 0011–0014, 0018, 0020 (contact in Core), 0021 (HDRP sky as planet).

## 1. Conventions (all of Core)

- **Units:** SI — m, kg, s, rad, N, K, Pa. Angles in radians everywhere in Core.
- **Axes:** right-handed. The **inertial axes** are shared by every frame: ecliptic of J2000 (X to the vernal
  equinox, Z to the ecliptic north pole). **Epoch:** `t = 0` is J2000 (2000-01-01 12:00 TT); simulation time
  is seconds since then (`double`).
- **Frames.** A state vector is always *body-centred inertial* (BCI): origin at the centre of a named body,
  inertial axes. *Body-fixed* rotates with the body (Z = spin axis, X through lat 0 / lon 0). *Vehicle frame*:
  origin at the vehicle's reference point, **+Z = nose (thrust axis), +Y = "up" for the crew, +X = right**.
  Attitude is the rotation vehicle → inertial. Angular velocity is stored in the vehicle frame.
- **Math:** `Spatium.Core.Math.Vector3d`, `QuaternionD` (Hamilton, `a * b` applies `b` first). Add what is
  missing (`Matrix3d` for inertia, `MathD` for angle wrapping, clamps) in that namespace.
- **Determinism:** rules §11.5. Iterate lists in index order; ids are stable ints/strings; no `Dictionary`
  iteration in a step, no LINQ in a step, no allocation in the per-step hot path where avoidable.
- **Style:** one type per file, `sealed` classes, interfaces first, XML doc on public members, no engine types,
  no statics holding state. Pure helpers may be `static` classes of functions. Namespace = folder.
- **Tests** (rules §12): engine-free NUnit under `Assets/_Project/Tests/EditMode/Core/<Area>/` (unit) and
  `Assets/_Project/Tests/EditMode/Sim/` (`SimulationGuardTests` — conservation, parity, determinism; and
  `MissionRunTests`, category `LongRun`). Assert against analytic values with a stated tolerance. Run with
  `tools/sim/core-test.sh` (plain .NET, no Unity, ~10 s). Do not write `.meta` files — the producer's
  integration import generates them.

## 2. Namespaces and who owns what

| Namespace (`Spatium.Core.`) | Holds |
|---|---|
| `Math` | `Vector3d`, `QuaternionD`, `Matrix3d`, `MathD` |
| `Bodies` | `BodyId`, `CelestialBodyDefinition`, `AtmosphereDefinition`, `IBodyCatalog`, `IEphemeris`, `IBodyFrames`, `GeodeticCoordinate` |
| `Orbits` | `StateVector`, `OrbitalElements`, `IOrbitMath` (Kepler: elements ↔ state, universal-variable propagation, apsides, period, anomalies, time to radius) |
| `Gravity` | `IGravityModel` + `PatchedConicsGravityModel`, `ReferenceChange` |
| `Prediction` | `ITrajectoryPredictor`, `TrajectoryPrediction`, `TrajectoryPatch`, `ManoeuvreNode`, encounter / closest-approach search |
| `Simulation` | `ISimulationClock`(+`Control`), `ISimulationCoordinator`, `ISimulationPhase`, `UniverseState`, `IUniverseReader`, `StepContext`, `SimulationSettings`, domain events (`ISimulationEventSink`) |
| `Vehicles` | `VehicleId`, `VehicleState`, `PartState`, `PartDefinition` + module definitions, `VehicleBlueprint`, `IPartCatalog`, `IVehicleFactory`, `IMassProperties`, staging/separation, `IVehicleReader` |
| `Flight` | `ControlInput`, `IControlInputBuffer`, attitude hold modes, `IAttitudeController`, flight computer |
| `Propulsion`, `Aerodynamics`, `Thermal`, `Structure`, `Contact`, `Resources`, `Power`, `Comms`, `LifeSupport` | one phase (+ its model interface) each, added by the milestone that needs it |
| `Terrain` | `ITerrainModel` — analytic height/normal/surface kind per body (pure function of coordinates and seed) |

## 3. Bodies, frames, orbits, gravity

```csharp
public readonly struct BodyId            // string-backed, e.g. "sun", "earth", "moon"; BodyId.None
public sealed class CelestialBodyDefinition {
    BodyId Id; string Name; BodyId Parent;            // Parent == None for the root (Sun)
    double GravitationalParameter;                    // μ, m³/s²
    double Radius;                                    // mean equatorial, m
    double SiderealRotationPeriod; double RotationAngleAtEpoch; Vector3d RotationAxis; // inertial unit vector
    OrbitalElements Orbit;                            // about Parent, mean elements at Epoch (ignored for root)
    double SphereOfInfluenceRadius;                   // a·(m/M)^(2/5); +∞ for the root
    AtmosphereDefinition Atmosphere;                  // AtmosphereDefinition.None when airless (Null Object)
}
public interface IBodyCatalog { IReadOnlyList<CelestialBodyDefinition> Bodies; CelestialBodyDefinition Get(BodyId id);
    BodyId Root; IReadOnlyList<BodyId> ChildrenOf(BodyId id); }
public interface IEphemeris {                          // bodies are always on rails (Kepler about their parent)
    StateVector StateRelativeToParent(BodyId body, double time);
    StateVector StateRelativeTo(BodyId body, BodyId origin, double time); }
public interface IBodyFrames {
    QuaternionD BodyFixedToInertial(BodyId body, double time);
    Vector3d SurfacePosition(BodyId body, GeodeticCoordinate where, double time);   // BCI
    GeodeticCoordinate ToGeodetic(BodyId body, Vector3d bciPosition, double time);  // spherical body: lat, lon, altitude
    Vector3d RotationVelocityAt(BodyId body, Vector3d bciPosition); }               // ω × r, BCI
public readonly struct StateVector { Vector3d Position; Vector3d Velocity; }
public readonly struct OrbitalElements { double SemiMajorAxis /* <0 hyperbolic */, Eccentricity, Inclination,
    LongitudeOfAscendingNode, ArgumentOfPeriapsis, MeanAnomalyAtEpoch, Epoch; }
public interface IOrbitMath {
    OrbitalElements ElementsFromState(StateVector state, double mu, double time);
    StateVector StateFromElements(OrbitalElements elements, double mu, double time);
    StateVector Propagate(StateVector state, double mu, double dt);     // universal variables: ellipse, parabola, hyperbola; dt may be negative
    /* + periapsis/apoapsis radius, period, true anomaly, time to next periapsis/apoapsis, time to reach a radius */ }
public interface IGravityModel {
    Vector3d AccelerationAt(BodyId referenceBody, Vector3d position, double time);  // in that body's BCI frame
    StateVector Coast(BodyId referenceBody, StateVector state, double time, double dt); // force-free motion; exact for conics
    bool TryFindReferenceChange(BodyId referenceBody, StateVector state, double time, double horizon, out ReferenceChange change);
}   // ReferenceChange { double Time; BodyId NewBody; StateVector StateInNewFrame; }
```

- **Patched conics:** acceleration is the reference body's point mass only; `Coast` is Kepler; a reference
  change is leaving the body's sphere of influence (to the parent) or entering a child's (found by a
  bracketed root search on distance to the child minus its SOI radius along the two conics). The state is
  re-expressed in the new frame with the ephemeris at that instant — position and velocity continuous.
- Nothing outside `Gravity` may know the model is patched conics (rules §11.3). The predictor and the
  coordinator use only `IGravityModel`.
- **Body data** (JPL/NASA public values) is authored on the engine side and mapped into
  `CelestialBodyDefinition`; tests build their own catalog with a small `TestBodies` helper holding the same
  published values (Sun, Earth, Moon) — test data, not a second home for tunables.

## 4. The simulation loop

```csharp
public interface ISimulationClock { double Time; double WarpRate; }
public interface ISimulationClockControl : ISimulationClock { void RequestWarpRate(double rate); }
public interface ISimulationPhase { double MaxStep { get; }   // largest dt this phase is valid for
    void Step(UniverseState universe, in StepContext context); }
public interface ISimulationCoordinator { void Advance(double frameSeconds); }  // the only thing that moves time
public interface IUniverseReader { double Time; IReadOnlyList<IVehicleReader> Vehicles; IVehicleReader ActiveVehicle; }
```

- **Fixed step** `SimulationSettings.FixedStep` = 0.02 s. `Advance` adds `frameSeconds × WarpRate` to an
  accumulator and takes whole steps, capped per frame (`MaxStepsPerFrame`, excess warp is dropped, never
  queued unboundedly).
- **Two regimes per vehicle** (rules §11.3), chosen by one `IRailsPolicy`:
  *off rails* — integrated by the phases at the fixed step; *on rails* — `Situation.Coasting`, no thrust, no
  atmosphere, no contact, no torque demand: advanced by `IGravityModel.Coast` in one jump per coordinator
  step of any size. When **every** vehicle is on rails the coordinator may take one large step per frame
  (`dt = frameSeconds × WarpRate`), split at the next reference change or scheduled event. Otherwise warp is
  *physics warp*: more fixed steps per frame, capped (×4). The handoff is `IRailsHandoff`, with a parity
  test both ways.
- **Phase order (written out in the composition root; each added by its milestone):**
  `Guidance → Control → RailsHandoff → Propulsion → Aerodynamics → Thermal → Gravity → Structure → Contact →
  Integration → Coast → ReferenceFrame (SOI) → Power → LifeSupport → Comms` (as built through Sprint 2 T1:
  everything except Thermal, Structure and the last three). Guidance programs (ascent now; the flight computer
  later) run **inside the step**, from a program carried on `ControlInput` — never per rendered frame.
  Force-producing phases write into the vehicle's per-step `ForceAccumulator` (totals plus a per-part force
  record for the structural model); `Integration` consumes it (RK4 for translation with gravity re-evaluated at
  sub-stages and the other forces held over the step; rotation by rigid-body Euler equations).
- **Events** leave Core through `ISimulationEventSink` (plain structs: `StageSeparated`, `ReferenceBodyChanged`,
  `VehicleDestroyed`, `PartBroken`, `EngineStateChanged`, `WarpRateChanged`, `TouchedDown`, …); the engine
  side forwards them to MessagePipe. Continuous data is read through `IUniverseReader` / `IVehicleReader`.
- **Control** arrives as values: the engine side writes the latest `ControlInput` per vehicle into
  `IControlInputBuffer`; the `Control` phase reads it at step time.

## 5. Vehicles (ADR-0018)

- **Data, not code:** `PartDefinition` (immutable) = id, name, dry mass, bounding cylinder (radius, length),
  centre-of-mass offset, attach nodes (id, position, direction, size), structural limits, thermal limits,
  aerodynamic coefficients, and a list of **module definitions** (`EngineModuleDefinition`,
  `TankModuleDefinition`, `DecouplerModuleDefinition`, `CommandModuleDefinition`, `RcsModuleDefinition`,
  `LandingLegModuleDefinition`, `HeatShieldModuleDefinition`, `ParachuteModuleDefinition`,
  `SolarPanelModuleDefinition`, `BatteryModuleDefinition`, `AntennaModuleDefinition`,
  `LifeSupportModuleDefinition`, `FairingModuleDefinition`, `LaunchClampModuleDefinition`). A new part is a
  new definition; a new module kind is a new definition type plus the phase that reads it. No `switch` on a
  part kind anywhere.
- `VehicleBlueprint` (the craft file's Core form): part placements (instance id, part id, parent instance,
  the two node ids, position and rotation in the vehicle frame) + the **stage list** (ordered groups of
  instance ids to activate). `IVehicleFactory.Create(blueprint, placement)` → `VehicleState`.
- `VehicleState`: id, name, reference body, position, velocity, attitude, angular velocity, `Situation`
  (`Prelaunch` held by clamps · `Flying` · `Coasting` · `Landed` · `Splashed` · `Destroyed`), parts
  (`PartState`: instance id, definition id, parent, placement, per-module runtime state — resource amounts,
  engine ignition/throttle/restarts, deployed flags, temperature), current stage index, mass properties
  cache (mass, centre of mass, inertia tensor — recomputed when mass or the part set changes).
- **Resources** are named (`ResourceId`: `"lox"`, `"rp1"`, `"methane"`, `"lh2"`, `"mmh"`, `"nto"`,
  `"electric_charge"`, `"oxygen"`, `"water"`, `"food"`, `"ablator"`); a `ResourceDefinition` gives density.
  Engines draw by mixture ratio from tanks reachable in their stage (simple rule: all tanks in the same
  decoupled section, drained evenly).
- **Separation** (staging, break) splits the part tree at a connection into two `VehicleState`s with linear
  and angular momentum conserved, plus the decoupler's ejection impulse.
- `IVehicleReader` exposes everything views and UI need (state vector, attitude, situation, mass, thrust,
  throttle, per-resource totals for the current stage, per-part read-only state, derived telemetry: altitude
  above the reference radius, surface and orbital speed, dynamic pressure, acceleration (g), apoapsis /
  periapsis through `IOrbitReader`). Derived values are computed by one service (`IVehicleTelemetry`), never by UI.

## 6. Ground and contact (ADR-0020)

Contact is computed in Core against `ITerrainModel` (height above the reference radius, normal, surface
kind: land / water / pad). Each part offers contact points (bottom rim; landing legs have a suspension
spring and damper); the `Contact` phase applies penalty-spring normal force, damping and Coulomb friction,
and reports touchdown speed. A vehicle at rest becomes `Landed`/`Splashed` and is pinned to the rotating
body (zero cost, exact at any warp) until a force wakes it. PhysX is not used for vehicles in the slice.

## 7. Engine side (for orientation; not Core)

- `Spatium.Gameplay`: definition assets + mappers to Core records; `SimulationRunner` (the one tickable that
  calls `ISimulationCoordinator.Advance` with `ITimeProvider` frame time); `IFloatingOrigin` and the
  scene-space mapper (Core right-handed `(x, y, z)` → Unity `(x, z, y)`); view controllers; input wrappers;
  camera rig; sky/planet presentation; MessagePipe forwarding of Core events.
- `Spatium.UI`: UI Toolkit documents and their controllers (ADR-0022). `Spatium.Meta`: save mapper/service.
