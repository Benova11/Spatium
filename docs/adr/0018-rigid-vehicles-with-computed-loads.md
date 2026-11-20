# ADR-0018: Vehicles are rigid bodies with computed structural loads

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben (GM)
- **Related:** Design spec §4.2, rules §11, [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md)

## Context

The genre's usual approach makes every part a physics body connected by joints. Vehicles then bend, wobble and
shake apart for solver reasons, performance falls with part count, and nothing can be time-warped or tested
without the engine.

## Decision

A vehicle is **one rigid body** in the pure simulation. Its mass, centre of mass and inertia tensor are computed
from its parts and updated as propellant drains. **Structural loads are computed analytically** at each
connection (axial, shear, bending) from the forces acting on the vehicle; a connection that exceeds its part's
limit breaks, splitting the vehicle into rigid bodies with momentum conserved. Structure is a Core contract
(`IStructuralModel`), so a flex model can be added later as another implementation without changing consumers.

## Alternatives considered

- **Per-part bodies with joints (PhysX)** — emergent flex, but unstable, slow and untestable. Rejected.
- **Rigid with no structural model** — simplest; but then nothing ever breaks and over-stress has no meaning. Rejected.

## Consequences

- **Positive:** stable at any size and warp rate; deterministic, explainable failures; cost is per vehicle, not
  per part.
- **Negative:** no flex-driven behaviour (bending rockets, resonance); the load model is our own work and must
  be validated by the `astrodynamicist`.
- **Follow-ups:** local PhysX is used for contact (landing legs, ground, collisions) only, on the vehicle as a
  compound collider — the Core ↔ PhysX boundary spike.
