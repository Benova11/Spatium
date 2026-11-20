# ADR-0016: The real Solar System at true scale

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben (GM)
- **Related:** Design spec §2, [ADR-0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md), [ADR-0012](0012-floating-origin-and-layered-scale-spaces.md)

## Context

The setting decides what data the game needs, how its physics can be verified, and how its planets are made.
The pitch is realism and photoreal visuals.

## Decision

Spatium is set in the **real Solar System at true scale**: real bodies with real radii, masses, rotation and
orbits from public sources (JPL/NASA), near-future real-world technology only. The first slice contains the Sun,
Earth and Moon. Body data is a ScriptableObject definition per body with a recorded source and epoch. Surfaces
are built from public elevation and imagery datasets plus procedural detail.

## Alternatives considered

- **Fictional hand-made system** — creative freedom, smaller planets possible; but no real data to build from,
  nothing to verify physics against, and weaker fit with "realistic". Rejected.
- **Procedural systems** — replayable, but the most engineering and the hardest to make photoreal. Rejected.
- **Scaled-down real system** — shorter flights and easier rendering, but breaks the realism pillar. Rejected.

## Consequences

- **Positive:** physics is checkable against real missions; real data gives a photoreal base; instant meaning for players.
- **Negative:** true-scale Earth is the hardest planet to render (ocean, clouds, cities avoided, 6,371 km radius);
  real delta-v budgets make launches long and demanding, so time warp and guidance assists are essential; each
  dataset's licence must be recorded (not all agency data is public domain).
- **Follow-ups:** the `astrodynamicist` supplies body data with sources; planet rendering spike (ADR-0012).
