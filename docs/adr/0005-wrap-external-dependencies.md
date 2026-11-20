# ADR-0005: Wrap all external dependencies behind interfaces

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [ADR-0002](0002-interface-first-solid-architecture.md), rules §10

## Context

Engine and third-party APIs (Addressables, Input System, time, PhysX, HDRP volumes, save, store) leak everywhere
if called directly, which makes code untestable and libraries impossible to swap. Spatium additionally needs
simulation time and physics to be controllable — warped, stepped and replayed — in tests and tools.

## Decision

We will reach every engine/third-party API only through our own interface (table in rules §10). PhysX is reached
only through the local-physics adapter; HDRP volumes and quality settings only through graphics services. Guards
enforce the boundaries that can be checked mechanically (Addressables is referenced only by `Spatium.Services`).

## Alternatives considered

- **Wrap only third-party, not Unity APIs** — rejected: time, input and physics are exactly what tests need to fake.

## Consequences

- **Positive:** testable, swappable, warpable.
- **Negative:** a wrapper per dependency.
