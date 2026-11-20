# ADR-0013: The gravity model sits behind an interface — patched conics first, n-body later

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Rules §11.3, [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md)

## Context

Ben wants a realistic simulation eventually. Full n-body gravity gives Lagrange points and realistic transfers,
but it needs numerical integration everywhere, makes long-range trajectory prediction and time warp expensive,
and makes orbits hard to read. Patched conics (one dominant body at a time, Kepler orbits, spheres of influence)
are analytic, exact under warp and easy to plan with — and are enough to prove the whole flight loop.

## Decision

We will start with **patched conics** and keep the choice replaceable:

- `IGravityModel` (acceleration and propagation for a state in a frame) and `ITrajectoryPredictor` (future path,
  encounters) are Core contracts. `PatchedConicsGravityModel` is the first implementation.
- **No consumer branches on the model.** UI, planning tools, saves and the coordinator talk to the contracts
  only. Model-specific concepts (sphere of influence, osculating elements) are exposed through role interfaces
  that an n-body model can also satisfy (e.g. "dominant body", "osculating orbit").
- Saves store **state vectors in a named frame**, never Kepler elements alone, so a save is valid under any model.
- An n-body model is added later as a second implementation, selected in the composition root (and by save/
  difficulty setting), with its own ADR for integrator choice and performance.

## Alternatives considered

- **N-body from day one** — the realistic end state, but it front-loads the hardest numerical and UX problems
  before anything flies. Rejected for the first slice.
- **Patched conics hard-wired** — cheapest now; makes realism a rewrite. Rejected.

## Consequences

- **Positive:** a flyable sandbox early; realism arrives without touching consumers.
- **Negative:** the contracts must be designed for both models up front, which costs design time and some
  abstraction a conics-only game would not need.
- **Follow-ups:** the `astrodynamicist` agent reviews the contracts against both models before they are frozen.
