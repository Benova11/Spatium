---
name: spatium-architecture
description: Use when writing, reviewing, refactoring, planning, or scaffolding any C#/Unity code for the Spatium space-flight sim — before creating a service, controller, view, factory, command, state machine, simulation phase, gravity model, integrator, ScriptableObject, or wiring dependencies. Loads Spatium's mandatory architecture rules (VContainer DI, MessagePipe, Addressables, passive Controllers/Views, commands, factories/pools, interface-first SOLID, pure double-precision simulation on a simulation clock, floating origin, swappable gravity model, Burst behind Core contracts) into context.
---

# Spatium Architecture

Spatium is a solo Unity desktop (HDRP) space-flight sandbox simulation: true scale, realistic physics, high-end
visuals. It follows a strict **interface-first SOLID** architecture.

## Do this first

**Read the canonical rules doc now:** `docs/architecture/spatium-architecture-rules.md`. It is the single source of
truth, with a review checklist. Do not rely on this summary alone.

## The non-negotiables (summary only)

- **Abstraction & SOLID for ALL systems.** Interface first, implement behind it, wire via VContainer. No static logic
  singletons, no `Find`/`FindObjectOfType` wiring, no `Resolve` outside `Spatium.App`.
- **Bootstrap:** `RootLifetimeScope` (preloaded prefab) → `ApplicationController` → `InitializeCommand` (explicit
  ordered list) → `IGameFlowService`. The sandbox scene's `SandboxLifetimeScope` registers the session. Init lives in commands.
- **Simulation:** pure steps in `Spatium.Core` over serializable `UniverseState`; world space is `double`, SI
  units, named reference frames. One `SimulationCoordinator` runs ordered `ISimulationPhase`s in fixed steps on
  `ISimulationClock`; time warp is the same step. On rails = analytic; off rails = integrated; one handoff service.
- **Scale:** scene positions only from `IFloatingOrigin`; never a world position in a `float`. Local / scaled /
  sky render layers. PhysX is local, behind `ILocalPhysicsWorld`, and never owns an orbit.
- **Swappable models:** `IGravityModel` / `ITrajectoryPredictor` (patched conics now, n-body later), `IIntegrator`.
  No consumer branches on the implementation. Fast paths are Burst implementations of Core interfaces with
  parity tests; no ECS.
- **Determinism:** named `RandomStreams` (PCG32), never `UnityEngine.Random`/`System.Random`; no wall clock.
- **Passive Views**, logic in injected controllers. **MessagePipe** for cross-system events (brokers declared in the
  root scope); continuous data via reader interfaces. **Factories + pools**. **Addressables** via `IAssetService`.
- **External APIs wrapped** (time, input, camera, save, audio, PhysX, HDRP volumes/quality, store).
- **Data:** ScriptableObjects for definitions/tunables, each number defined once, SI units; new content kinds are
  data, not code; `UniverseState` (Core) vs the save (Meta).
- **Assemblies:** `Spatium.Core` is engine-free and never depends upward; guards enforce it.
- **Tests:** essential only, against analytic results (orbit period, vis-viva, conservation, parity).

## Related

- Global Unity/SOLID rules: `~/.claude/CLAUDE.md`.
- Review: the **unity-reviewer** agent (`.claude/agents/unity-reviewer.md`).
