# ADR-0014: Fast paths are Burst/Jobs implementations behind Core contracts — no ECS for now

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Rules §11.6 and §13, [ADR-0002](0002-interface-first-solid-architecture.md), [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md)

## Context

Spatium must scale to heavy physics (many-part vehicles, n-body, trajectory prediction) and procedural planets.
`Spatium.Core` is engine-free C#, which is testable but not the fastest thing Unity can run. Burst and the job
system give large speed-ups for numeric code, but Burst-compatible code (structs, native containers, no managed
references) reads and tests differently.

## Decision

- Every rule has a **reference implementation** in `Spatium.Core`: plain, readable C#, tested against analytic results.
- When **profiling in a built player** shows a hot path, we add a **Burst/Jobs implementation of the same Core
  interface** on the engine side (`Spatium.Gameplay`, or a dedicated assembly once it grows), choose it in the
  composition root, and add a **parity test** against the reference.
- Core data that is likely to cross into jobs is designed as **blittable structs** from the start.
- **No Entities/ECS for gameplay** until a new ADR shows it is needed. Burst, Collections and Mathematics are in
  the manifest; `Spatium.Core` does not reference them.

## Alternatives considered

- **Burst-first Core** — fastest, but Core would depend on Unity packages and lose its purity guard. Rejected.
- **ECS/DOTS throughout** — see ADR-0002. Rejected for now.
- **Native plugin (C++/Rust)** — fast, but a second toolchain and build matrix. Rejected.

## Consequences

- **Positive:** correctness is established once, in simple code; speed is added where measured, without touching
  consumers.
- **Negative:** hot paths exist twice and must be kept in parity.
