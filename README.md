# Spatium

A space-flight simulation and launch-company game, built in Unity on a physics core that runs without the engine.
You design a rocket, the game flies it on the real simulation to find out what it can carry, and you run a launch
company on those numbers. The Solar System is at true scale and the flight physics is validated against analytic
results.

**Status:** work in progress, solo project, started November 2026. A playable year-one prototype of the company
game exists, and an earlier flight slice flies a full Earth–Moon–Earth mission. macOS build; not released.

![Lift-off of the first flight, flown live by the program the proof found](docs/captures/2026-11-30-sprint8-t6-watch/04_lift_off.png)

| | |
|---|---|
| ![Upper stage burning toward orbit with the fuel reserve forecast](docs/captures/2026-11-30-sprint8-t6-watch/10_upper_stage_with_the_margins.png) | ![Design desk: a stretched rocket with its proven payloads](docs/captures/2026-11-30-sprint8-t5-design-desk/04_desk_proof_report.png) |
| Upper stage at 136 km. The reserve forecast is compared with what the proof predicted. | The design desk. Each payload figure comes from a flight in the simulation, not a formula. |

## What is in it

**A flight simulation core (`Spatium.Core`, about 64,000 lines of C#).** Pure, double-precision, SI units, no
engine types. It compiles and tests on the plain .NET SDK without Unity.

- **Orbits and gravity:** Kepler orbits with universal-variable propagation, patched conics behind an
  `IGravityModel` interface so an n-body model can replace it, sphere-of-influence changes, a trajectory predictor
  with manoeuvre nodes and encounter search.
- **Time warp is the same simulation.** One coordinator advances fixed steps on a simulation clock; coasting
  vehicles go "on rails" and jump analytically. Tests check that 1× stepping and 100,000× rails reach the same
  state.
- **Vehicles:** one rigid body per vehicle, with mass properties, staging and separation, and analytically
  computed connection loads that can break the vehicle up (no joints, no wobble).
- **Ascent and atmosphere:** US Standard Atmosphere 1976, engine performance against ambient pressure,
  aerodynamics with stack shadowing and slender-body lift, ascent guidance that runs inside the step.
- **Entry and landing:** stagnation-point heating (Sutton–Graves convective, Tauber–Sutton radiative), heat shields, parachutes, water and ground contact,
  lunar descent over terrain built from NASA LOLA elevation data.
- **Spacecraft systems:** power, life support, communications and attitude-control propellant.

**A design-to-proof pipeline.** A rocket is described by a short sheet (engines, tank lengths, stages). The game
sizes its structure for the loads, then flies it headlessly on background threads, searching for a workable
ascent and reporting payload to each orbit with the fuel reserve left over. Of 49 generated designs, 24 fly and 25
are refused with a stated reason.

**A launch-company game on top (`Spatium.Company`).** Jobs, a rival, a factory, a manifest and a calendar, all
running on the proven numbers. Its command log replays bit for bit. A first flight of a new design is flown live
in the 3D scene by the same program the proof found.

**The engine side.** Unity 6 with HDRP. A floating origin keeps a `float` scene accurate inside a `double` world,
with separate local, scaled and sky layers. Earth is drawn through HDRP's physically based sky and the Moon from terrain
patches; vehicle parts are procedural Blender models that pass a headless validation gate before import.

## How it is verified

| Check | Result (30 Nov 2026) |
|---|---|
| Unit and rules tests | 1018 of 1018 pass |
| Long-running mission tests (whole flights in the simulation) | 85 of 85, plus 9 of 9 for the company year |
| Simulation guards | 17 of 17 |
| Architecture guards (dependency and layering rules as tests) | 12 of 12 |

Tests assert against analytic results with a stated tolerance, not against the code's own earlier output. The
simulation guards include:

- energy and angular momentum conserved over 1000 orbits at 100,000× warp;
- a circular orbit under RK4 at the fixed step holds its energy and radius;
- the hand-off between stepped physics and rails never changes the state, and the path matches Kepler;
- a translunar coast enters the Moon's sphere of influence at the same time and state at any warp;
- two runs with the same inputs are bit-identical;
- frame timing does not change the state reached after the same number of steps.

The reference mission flies Earth → Moon landing → Earth and splashes down at 8.6 m/s after 6 days 21 hours, with
the in-game flight matching the engine-free one.

```
tools/sim/core-test.sh                                   # core tests on plain .NET, about 10 s, no Unity
tools/sim/core-test.sh --filter "TestCategory=LongRun"   # whole missions (about 90 minutes)
tools/gauntlet/gauntlet.sh                               # compile, guards and the Unity test suite, headless
```

## Architecture

Interface-first, with dependency injection (VContainer), message channels (MessagePipe) and async through UniTask.
Rules live in engine-free assemblies; MonoBehaviours are passive views.

| Assembly | Holds |
|---|---|
| `Spatium.Core` | the simulation: orbits, gravity, vehicles, propulsion, aerodynamics, thermal, structure, guidance, planning |
| `Spatium.Company` | the company game's rules; compiles without Core, so the two cannot leak into each other |
| `Spatium.Gameplay` | session loop, floating origin, cameras, vehicle views, the proof service |
| `Spatium.UI` | UI Toolkit screens: flight HUD, map, assembly, board, design desk |
| `Spatium.Services`, `Spatium.Meta`, `Spatium.App` | assets, storage and telemetry; saves and craft files; composition roots and flow |

Decisions are recorded as ADRs in [`docs/adr/`](docs/adr/README.md). Some to start with:

- [ADR-0011](docs/adr/0011-pure-double-precision-simulation-on-a-simulation-clock.md): pure double-precision simulation on a simulation clock
- [ADR-0012](docs/adr/0012-floating-origin-and-layered-scale-spaces.md): floating origin and layered scale spaces
- [ADR-0013](docs/adr/0013-gravity-model-behind-an-interface.md): the gravity model behind an interface
- [ADR-0018](docs/adr/0018-rigid-vehicles-with-computed-loads.md): rigid vehicles with computed loads

Further reading: the [simulation contracts](docs/specs/2026-11-20-simulation-architecture.md), the
[architecture rules](docs/architecture/spatium-architecture-rules.md), the
[project status](docs/PROJECT-STATUS.md) and the [company game concept](docs/specs/2026-11-25-company-game-concept.md).

## How it is built

This is a solo project developed with AI coding agents. I set the direction and design, make the decisions
recorded in the ADRs, and give the play-test verdicts. Claude (Anthropic) plans the sprints and writes the code
under an architecture rule set, and every change passes the same gate before it merges: compile, architecture
guards, tests, an independent code review and the simulation guards. Physics rules are checked by a separate
review against published references. The process is in
[ADR-0015](docs/adr/0015-studio-model-gm-producer-agent-team.md); sprint boards are in [`docs/plans/`](docs/plans/).

## Known limits

- The company game models one year; year two is not built.
- High orbit payloads are estimated, not flown.
- Gravity is patched conics. N-body is planned behind the same interface.
- No docking; the lunar mission is a single launch.
- The prototype has been run through scripted captures and automated tests. Hands-on playtesting of the current
  build is in progress.
- Windows is not built yet.

## Requirements

Unity `6000.6.7f1` with HDRP, on macOS. The core tests need only the .NET SDK. Assets are stored with Git LFS.

Imagery and elevation data: NASA (public domain). Textures: Poly Haven (CC0).
