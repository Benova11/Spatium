# ADR-0020: Vehicle–ground contact is computed in Core; no PhysX for vehicles in the slice

- **Status:** Accepted (producer, under the GM's standing approval of 2026-11-20; GM may overturn)
- **Date:** 2026-11-20
- **Related:** [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md), [ADR-0018](0018-rigid-vehicles-with-computed-loads.md) (replaces its PhysX follow-up), rules §11.4, simulation spec §6

## Context

ADR-0011/0018 left a spike: where the pure simulation meets PhysX for contact. Every contact the first slice
needs is a rigid vehicle against a body's surface: pad hold, lunar touchdown on legs, splashdown. There is no
vehicle–vehicle contact (docking is out of scope).

## Decision

Contact is a **Core phase** against `ITerrainModel` (an analytic height, normal and surface kind per body):
contact points per part, penalty spring + damper normal force, Coulomb friction, leg suspension as data. A
vehicle at rest is pinned to the rotating body until a force wakes it. PhysX is not used for vehicles.
`ILocalPhysicsWorld` stays in the rules as the seam for later needs (debris piles, rovers, docking).

## Alternatives considered

- **PhysX compound collider per vehicle, forces fed back into Core** — two owners of one state, non-deterministic,
  not testable headlessly, breaks under time warp. Rejected for the slice.

## Consequences

- **Positive:** landing is deterministic, unit-tested and runs in the headless mission runner; the terrain the
  player lands on is exactly the terrain the simulation sees (one function).
- **Negative:** the terrain mesh must be generated from the same `ITerrainModel`; no free rigid-body pile-ups.
