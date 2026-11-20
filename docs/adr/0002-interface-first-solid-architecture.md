# ADR-0002: Interface-first SOLID architecture for all systems

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** [Architecture rules](../architecture/spatium-architecture-rules.md), `~/.claude/CLAUDE.md` (global Unity rules), Riser ADR-0002, Pond ADR-0002

## Context

Spatium is a space-flight simulation that will grow for a long time: gravity models, integrators, parts, engines,
planets, atmospheres, rendering tiers. The physics must be testable without the engine because correctness is the
product, and several pieces are known to be replaced later (patched conics → n-body, reference C# → Burst). The
same rule set already works on Riser and Pond.

## Decision

We will follow interface-first SOLID for **every** system, as written in
`docs/architecture/spatium-architecture-rules.md`: interfaces first, DI-wired, passive views, commands for init,
state machines for flow, factories + pools, ScriptableObject config, and pure simulation rules in an engine-free
`Spatium.Core` with edit-mode tests. The rules doc is canonical and non-negotiable.

## Alternatives considered

- **Conventional MonoBehaviour architecture** — faster to start; physics tied to `FixedUpdate` and `Rigidbody`
  cannot be tested, warped or swapped. Rejected.
- **Full ECS/DOTS from day one** — maximum throughput, but a heavy framework before the hot paths are known, and
  it fights the interface-first rule. Rejected for now; see [ADR-0014](0014-burst-implementations-behind-core-contracts.md).

## Consequences

- **Positive:** physics is unit-testable against analytic results; models and implementations swap without
  touching consumers; content scales by data.
- **Negative:** more types and ceremony per feature.
- **Follow-ups:** guard tests enforce assembly boundaries (`ArchitectureGuardTests`); `unity-reviewer` checks the rest.
