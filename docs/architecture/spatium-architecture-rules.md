# Spatium — Architecture Rules (canonical)

**The single source of truth for Spatium's architecture.** The project skill (`.claude/skills/spatium-architecture`),
the Codex skill (`.agents/skills/spatium-architecture`) and the review agent (`.claude/agents/unity-reviewer.md`)
all read this file. Update it here; everything else references it. The global rules in `~/.claude/CLAUDE.md`
(Unity SOLID) apply too; where this doc is more specific, it wins.

Decision record: [ADR-0002](../adr/0002-interface-first-solid-architecture.md),
[ADR-0003](../adr/0003-vcontainer-messagepipe-unitask.md), [ADR-0005](../adr/0005-wrap-external-dependencies.md),
[ADR-0011](../adr/0011-pure-double-precision-simulation-on-a-simulation-clock.md),
[ADR-0012](../adr/0012-floating-origin-and-layered-scale-spaces.md),
[ADR-0013](../adr/0013-gravity-model-behind-an-interface.md),
[ADR-0014](../adr/0014-burst-implementations-behind-core-contracts.md).

---

## 0. The governing rule (non-negotiable)

**Abstraction & SOLID for ALL systems, not just external dependencies.** Every system talks to every other
through an interface. Define the contract first, implement behind it, wire it through DI. This covers our own
services, controllers, factories, state machines, commands, simulation phases, gravity models and integrators —
not only third-party wrappers.

## 1. Dependency injection (VContainer)

- Constructor injection, registered in a `LifetimeScope`. **No `static` logic singletons, no `Find` /
  `FindObjectOfType` for wiring, no `Resolve` outside composition roots.**
- Scopes: `RootLifetimeScope` (app-wide; a prefab preloaded through `VContainerSettings`) →
  `SandboxLifetimeScope` (the sandbox scene: simulation, floating origin, views, camera, controllers). Every other
  scene has its own scope: `EntryLifetimeScope`, `AssemblyLifetimeScope`, `CompanyLifetimeScope` (the company game:
  its rules, the flight side behind its contracts, saves, screens).
- **A flight scene is registered once.** The Test Range (`SandboxLifetimeScope`) and a company flight being watched
  (`WatchLifetimeScope`) both derive from `FlightSceneScope` and register the same simulation and views through
  `FlightSceneInstaller`; each writes out only its own frame order, startup list and entry points. Watch registers no
  input for the vehicle: the proof's program, engaged by `WatchDirector`, is all it gets.
- **A child scope takes its parent through one link.** The Watch scene loads beside the company scene with its scope a
  child of the company's. A child that asks for a parent's `Scoped` service is given a *new copy* (VContainer), so the
  child takes one `Singleton` link object (`WatchCompanyLink`) and registers its members as instances.
- Registration lives only in `Spatium.App`. Large scopes split into `Installers/` (one per feature).
- One constructor per class; more than 7 dependencies is a split-or-justify trigger — group related deps
  behind a facade.

## 2. Interfaces first

- Every service, controller, factory, state machine, simulation phase, gravity model and integrator has an
  interface. Callers depend on it.
- Role-sized interfaces (ISP): read-only consumers get a reader (`ISimulationStateReader`, `IOrbitReader`), not
  the mutator. No `bool` feature-flag parameters.
- Optional collaborators are Null Objects, never `null`. No `NotImplementedException`.
- Interchangeable implementations (LSP): a consumer never branches on which gravity model, integrator or
  quality tier it holds.

## 3. Bootstrap & flow

- `ApplicationController` (`IAsyncStartable`) runs `IInitializeCommand` — an **explicit ordered list** of
  `IAsyncCommand`s written out in `RootLifetimeScope` — then hands off to `IGameFlowService`.
- System startup lives in commands, **never** in `Awake`/`Start` ordering. A sandbox session runs its own
  ordered startup list (load universe definition → load/create state → warm pools → present).

## 4. State machines

- Generic `IState { OnEnter, OnExit, Tick }` + `StateMachine`, ticked only by `StateMachineManager`.
- Game flow: `Boot → Entry → Assembly ⇄ Sandbox` (the Test Range) and `Entry ⇄ Company`; inside the company scene its
  own machine, `Board ⇄ Jobs ⇄ Design ⇄ Watch → Record` (`ICompanyFlowStateMachine`). The Watch state opens the launch scene
  through `IWatchStage` and closes it on exit; a new company starts in it (the opening flight on the pad).
- Each machine has its own contract (`IGameFlowStateMachine`, …) and its states a marker interface
  (`IGameFlowState`). Never register a bare `IStateMachine`/`IState`.
- States orchestrate only — **no physics or orbit math in a state.**

## 5. Messaging (MessagePipe)

- Cross-system events are typed MessagePipe channels (`IPublisher<T>` / `ISubscriber<T>`), every broker declared
  in `RootLifetimeScope.RegisterMessaging`. No static event bus, no `UnityEvent` wiring across systems.
- The simulation publishes domain events (sphere of influence changed, stage separated, vehicle destroyed, warp
  rate changed); audio, VFX, UI and saves subscribe. The simulation never knows they exist.
- Per-frame continuous data (positions, orientation, telemetry) is **read from a reader interface**, not
  published as events.
- Subscriptions are disposed (`DisposableBag`) with the owner.

## 6. Controllers ↔ Views (passive view)

- **Views** are thin `MonoBehaviour`s: `[SerializeField]` refs + imperative setters. No decisions, no branching.
- **Controllers** are plain injected C# classes: they subscribe to channels, read state, drive views.
- Views raise player intents (throttle, stage, select, place a manoeuvre) as events the controller handles.
- A vehicle's *view* (meshes, VFX, colliders) is presentation. Its *truth* (mass, state vector, resources) is a
  record in the pure simulation state. A view never owns truth.

## 7. Factories & pools

- Runtime instances (vehicle parts, debris, effects, markers, terrain patches) come from **factories** fed by
  ScriptableObject definitions, drawn from **pools** warmed by the session's startup commands. No scattered
  `Instantiate`/`Destroy`.
- **A new content kind is data, not code (OCP):** a new part, engine, propellant, celestial body or effect is a
  ScriptableObject entry or a registered strategy. A `switch` on a kind enum lives in one table or factory only;
  category checks go behind one query service.

## 8. Assets (Addressables)

- All content loads through `IAssetService` (Addressables) by address or label. **No `Resources/`**, no hard
  scene references. Only `Boot` is a build scene; the sandbox scene is addressable (`Scenes/Sandbox`).
- Carve-outs: packages' own settings folders (e.g. `Assets/TextMesh Pro/Resources/`, HDRP defaults). Nothing of
  ours calls `Resources.Load`.
- Planet-scale content (terrain tiles, textures) streams by label and distance through `IAssetService`; nothing
  planet-sized is loaded whole.

## 9. Data & state

- ScriptableObjects for all definitions and tunables — celestial bodies, parts, engines, propellants,
  atmosphere curves, quality tiers. **No mutable runtime state in SO assets.**
- **One home per number:** each tunable and physical constant is defined once; UI and diagnostics read it,
  never copy it. Each derived result (orbital elements, delta-v, stage order) is computed by one service.
- **SI units everywhere in Core** — metres, kilograms, seconds, radians, newtons. Unit conversion happens only
  at the UI edge, in one formatter service.
- **`UniverseState`** (pure C#, `Spatium.Core`) is the live simulation. The **save** (`Spatium.Meta`) is its
  persisted form plus meta (settings, craft files). Conversion is one mapper; neither references the other's
  types elsewhere.
- Definitions cross into Core as plain immutable records built by a mapper in `Spatium.Gameplay` — Core never
  sees a `ScriptableObject`.

## 10. External dependencies are wrapped

Gameplay/app code never touches a third-party or engine API directly:

| Dependency | Wrapper |
|---|---|
| Addressables | `IAssetService` (enforced by a guard) |
| `UnityEngine.Time` | `ITimeProvider` (frame time only — simulation time is `ISimulationClock`, §11) |
| `Debug.Log` | `ILogService` |
| Input System | `IFlightInput`, `ICameraInput`, … — when they land; only the wrapper references the Input System |
| Cinemachine | `ICameraRigService` |
| Save / Newtonsoft | `ISaveService` |
| Audio | `IAudioService` |
| PhysX (`Rigidbody`, joints, queries) | `ILocalPhysicsWorld` and friends — only the local-physics adapter touches PhysX; pointer picking is `IPartPicker` (`PhysicsPartPicker`, the hall's raycast adapter) |
| HDRP volumes, sky, quality settings | `IGraphicsQualityService`, `ISkyService` — gameplay never edits a `Volume` |
| Store, achievements, cloud save | `IStoreService`, … (`Spatium.Platform`) |
| Command line, device, user settings | read **once** into an injected options service |

Async is **UniTask** (cancellable), never coroutines for anything non-trivial.

## 11. Simulation, time, scale & determinism

Spatium simulates from centimetres at a docking port to billions of metres between planets, at 1× and at
100,000× time warp. These rules keep that correct, testable and fast.

### 11.1 The simulation is pure and double precision

- **Every rule lives in `Spatium.Core`** — orbits, gravity, integration, staging, propulsion, mass and resource
  flow, atmosphere, heating — as pure steps over explicit, serializable state. No engine types, no reading
  clocks or input inside a step; inputs (control, dt) arrive as values.
- **World-space quantities are `double`** (`Vector3d`, `QuaternionD` in Core). `float`/`Vector3` exists only on
  the engine side of the floating origin (§11.4). **Never store a world position in a `float`.**
- **Reference frames are explicit.** A state vector names its frame (body-centred inertial, body-fixed, local).
  Frame conversion is one service; no ad-hoc "subtract the planet position".

### 11.2 One simulation clock, one coordinator

- **`ISimulationClock`** owns simulation time (a `double`, seconds since epoch) and the warp rate. Nothing in
  the simulation reads `ITimeProvider` or `UnityEngine.Time`.
- A single **`SimulationCoordinator`** is the session's only tickable that advances the simulation, running
  `ISimulationPhase`s in one explicit, written-out order with a **fixed step**. Frame time is converted to
  whole fixed steps by an accumulator; leftover time is carried, and the render side interpolates.
- **Time warp is the same step**, taken more times or with a larger permitted dt — never a separate formula.
  Each phase declares the largest step it is valid for; the coordinator respects the smallest.

### 11.3 On rails vs. off rails

- **On rails:** a vehicle not under thrust, drag or contact follows an analytic trajectory from the
  `IGravityModel` — exact at any warp. **Off rails:** a vehicle under force is numerically integrated by an
  `IIntegrator`. The handoff both ways is one service with a parity test (state before = state after).
- **The gravity model is swappable** ([ADR-0013](../adr/0013-gravity-model-behind-an-interface.md)): patched
  conics first, n-body later, behind `IGravityModel` / `ITrajectoryPredictor`. Nothing outside the model knows
  which one is running — no `if (patchedConics)` anywhere.

- **A vehicle is one rigid body** ([ADR-0018](../adr/0018-rigid-vehicles-with-computed-loads.md)): mass
  properties are computed from its parts; connection loads come from `IStructuralModel`; a break splits it into
  rigid bodies with momentum conserved. No per-part physics bodies or joints.

### 11.4 Floating origin and scale spaces ([ADR-0012](../adr/0012-floating-origin-and-layered-scale-spaces.md))

- The Unity scene is a **small window around a focus** (the active vehicle or camera). `IFloatingOrigin` owns
  the world-to-scene transform; views get scene positions only from it. When the focus drifts past a threshold
  the origin shifts, in one place, and announces it.
- **Rendering is layered by scale:** *local space* (true scale, metres, near the focus), *scaled space*
  (planets and orbits at a fixed scale-down, drawn behind), and the *sky*. Each layer has its own camera/range;
  a body crosses layers through one service.
- **Local physics is local.** PhysX simulates only what is near the focus, in scene space, behind
  `ILocalPhysicsWorld`. Core is the truth: local physics reports forces/contacts into the step and receives
  state back; it is never the owner of a vehicle's orbit.

### 11.5 Determinism

- Same state + same inputs + same step sequence → same result, bit for bit, on one machine/build. No
  `Dictionary` iteration order, wall-clock reads or unseeded randomness in a step.
- **Seeded randomness** uses named streams from `RandomStreams` (PCG32, serializable; a stream per system),
  keyed by the save's seed. **Never `UnityEngine.Random`** or `System.Random` for anything that affects state.
- Procedural content (terrain, craters, scatter) is a pure function of seed and coordinates.

### 11.6 Fast paths ([ADR-0014](../adr/0014-burst-implementations-behind-core-contracts.md))

- Core holds the **reference implementation** of every rule: plain, readable, tested C#.
- Where profiling shows a hot path (n-body, many-part integration, terrain generation), a **Burst/Jobs
  implementation** of the same Core interface lives in `Spatium.Gameplay` (or a dedicated assembly when it
  grows), selected in the composition root, with a **parity test** against the reference.
- No ECS/Entities for gameplay until an ADR says so.

## 12. Assemblies & testing

```
Spatium.Core (pure C#, noEngineReferences)        Spatium.Company (pure C#, references nothing)
   ↑                                                 ↑ (Gameplay, UI and App only)
Spatium.Services ← Spatium.Gameplay ← Spatium.UI
                ← Spatium.Meta
                ← Spatium.Platform
   ↑
Spatium.App (composition roots; nothing references it)
Editor-only: Spatium.EditorTools · Tests: Spatium.Tests.EditMode, Spatium.Tests.PlayMode
```

- **Core never depends upward** and never sees UnityEngine. Gameplay never references UI/Meta/Platform.
  `ArchitectureGuardTests` enforce these.
- **The company game is a second pure assembly** ([ADR-0025](../adr/0025-the-builder-a-launch-company-game.md)):
  `Spatium.Company` references nothing — not Core — and sees the flight simulation only through its own contracts
  (`Spatium.Company.Flight`: `IFlightEstimator`, `IFlightResolver`, `IDesignCostInputs`). Core never references it.
- **Flight adapters live in `Spatium.Gameplay`** (`Gameplay/Company`): the classes that implement the company's flight
  contracts over Core (the sheet mapping, the estimator on the hall estimate, the proof flights and the proof service),
  and a scenario's table in parts terms. Gameplay is the one assembly that sees both. `Spatium.App` only registers them
  (`CompanyFlightInstaller`) and fills their settings from the game's assets; no adapter logic in a composition root, none
  in Company or Core. A contract returns a refusal in plain words; an adapter never throws for a sheet the parts cannot build.
- Company state changes only by command through the session (`ICompanyCommands` for screens); a result that arrives from
  the flight side (a proof) is itself a command, applied on the main thread. A command says whose it is (`CommandSource`):
  only the player's are decisions — Undo takes back those, never the app's own bookkeeping. Screens read the company's read models
  when its revision moves, never per frame. A read model too slow for a frame (a draft's instant estimate, the chief
  engineer's search) is read off the main thread on a copy of the state made on it, and handed back there (`IDeskReadings`).
  A screen's own working state (the desk's draft) is not company state; a proof's verdict is a kind and its numbers, worded
  by the UI text tables, and company numbers are formatted by `ICompanyFormatter` only.
- **A watched flight is the company's flight** (`Gameplay/Company/Watch`). Its go is booked when it is given, like any go
  (`IWatchDesk`); the record booked is the flight watched, and only its reveal and its orbital records wait for the
  watching. That a flight was watched, and that what it left in orbit is filed, are notes in the year, by command
  (`MarkFlightWatched`, `MarkFlightFiled`): `IWatchFiling` files what the year still owes, never what the registry
  happens to lack. The draw reaches the simulation as inputs only — the engines' day (one factor
  on specific impulse) found so the flight ends with the Δv to spare the resolution says, and the propulsion lost at the
  beat when a part fails (`IWatchPlanner`) — flown once headlessly as the flight of record, then again in the scene.
- Diagnostics and dev/test tooling live in their own assemblies, out of shipping builds. Editor tooling and
  test assemblies may reference `Spatium.App` and Addressables when they need to (the scaffold builds the scope
  prefabs); no shipped assembly may.
- **Essential tests only:** rules, invariants (energy and angular momentum conserved on rails; rails ↔ physics
  handoff parity; warp parity — N small steps ≈ one analytic jump; frame round trips), save round trips, Burst
  parity, and real bugs. No null-check, setter or restated-constant tests.
- Physics tests assert against **known analytic results** (circular orbit period, Hohmann delta-v, vis-viva)
  with a stated tolerance, not against the code's own output.
- Play-mode tests only where real rendering, PhysX or the player loop is under test.

## 13. Performance & graphics (desktop, HDRP)

- No allocations, LINQ, `GetComponent`, `Find` or `Camera.main` in per-frame paths — cache at init.
- Pool everything spawned more than once.
- **Quality scales by data:** HDRP features (volumetric clouds, ray tracing, shadow distance, terrain detail)
  are selected by quality-tier assets through `IGraphicsQualityService`. No `if (highEnd)` in gameplay or views.
- Heavy work (terrain meshing, trajectory prediction, n-body) runs off the main thread in jobs or UniTask
  thread-pool work behind an interface, with results applied on the main thread in one place.
- Budgets (frame time per system, tris, draw calls, VRAM) live in the art pipeline spec and are measured in a
  built player on the reference machines, not in the editor.

---

## Quick review checklist

- [ ] New system exposes an **interface**, is registered in a scope, injected — not `new`'d, not static.
- [ ] No `Find`/`FindObjectOfType` wiring, no `Resolve` outside `Spatium.App`.
- [ ] MonoBehaviour is a **passive view**; logic is in an injected controller.
- [ ] Cross-system events via a **MessagePipe channel** declared in the root scope; continuous data via a reader.
- [ ] Spawned objects via **factory + pool**; new content kinds are data, no kind `switch` outside one table.
- [ ] Content via `IAssetService`; no `Resources/`.
- [ ] Engine/third-party APIs only through their wrapper (PhysX and HDRP volumes included).
- [ ] Definitions/tunables in ScriptableObjects, defined once, SI units; no mutable state in SOs.
- [ ] Simulation rules pure in `Spatium.Core`, `double` world space, explicit frames, stepped by the one
      coordinator on `ISimulationClock`, with tests against analytic results.
- [ ] Scene positions come from `IFloatingOrigin`; no world position in a `float`.
- [ ] No branching on which gravity model / integrator / quality tier is active.
- [ ] Seeded logic uses named `RandomStreams`.
- [ ] No per-frame allocations / `GetComponent` / `Find`.
