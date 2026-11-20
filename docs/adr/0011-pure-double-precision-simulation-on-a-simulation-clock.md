# ADR-0011: The simulation is pure, double precision, and stepped on its own clock

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Rules §11, Pond ADR-0011, `docs/specs/2026-11-20-spatium-vision-seed.md`

## Context

A space-flight sim spans centimetres (docking) to billions of metres (interplanetary), and seconds to years
(time warp). Unity's `float` world and `FixedUpdate`/PhysX cannot carry that: a 32-bit position jitters by
metres at planetary distances, and PhysX cannot be warped 100,000× or tested without the engine. The genre's
best-known failures (wobbling, exploding and drifting vehicles) come from letting the engine's physics own the truth.

## Decision

The simulation is a **pure step in `Spatium.Core`** over explicit, serializable `UniverseState`:

- **World-space quantities are `double`**, in SI units, in **named reference frames**. `float` exists only on
  the engine side of the floating origin ([ADR-0012](0012-floating-origin-and-layered-scale-spaces.md)).
- **`ISimulationClock`** owns simulation time and warp. One **`SimulationCoordinator`** advances the simulation
  in **fixed steps**, running ordered `ISimulationPhase`s. Frame time never enters a rule.
- **Time warp is the same step**, taken more often or larger within each phase's declared validity — never a
  second formula.
- **On rails / off rails:** unforced vehicles follow analytic trajectories; forced ones are integrated
  numerically; one service hands a vehicle between the two with parity.
- **Deterministic** on one machine/build: seeded named PRNG streams, no wall clock, no unordered iteration.
- PhysX is a **local collaborator** for contact and articulated-part behaviour near the focus, behind an
  interface; it reports into the step and never owns an orbit.

## Alternatives considered

- **PhysX as the truth with a floating origin** (the common approach) — quick to start; cannot warp, cannot be
  unit tested, is not deterministic, and couples vehicle stability to solver quirks. Rejected.
- **Unity Physics (DOTS)** — deterministic and stateless, but still `float` and tied to ECS. Rejected as the
  truth; may be reconsidered as the *local* physics adapter.
- **`decimal` or fixed point** — slower, no hardware support, no benefit over `double` at solar-system scale. Rejected.

## Consequences

- **Positive:** physics is tested against analytic results; warp is exact on rails; saves and replays are
  reproducible; the engine's physics can be replaced.
- **Negative:** we write and own our math types, frames and integrators; the boundary between Core truth and
  local PhysX needs careful design (the first technical spike).
- **Follow-ups:** `SimulationGuardTests` (gauntlet gate 5) once the coordinator exists; a headless mission runner
  (`tools/sim/`).
