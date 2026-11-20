# ADR-0017: Crew is implied — no characters are modelled

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben (GM)
- **Related:** Design spec §4.3 and §6

## Context

Astronauts drive the largest art and animation cost in the genre (models, rigs, animation, a second control
scheme for walking and spacewalks). Without any human presence the game loses the cockpit view and its stakes.

## Decision

Vehicles are **crewed in the fiction** — capsules have seats, crew capacity, a first-person cockpit view and
life-support needs — but **no character is modelled, animated or controlled**. There is no walking or
spacewalking. Crew is a count and a set of consumption rates in the simulation.

## Alternatives considered

- **Uncrewed only** — smallest scope; loses the cockpit view. Rejected.
- **Visible, controllable astronauts** — most immersive, far beyond a solo project's first release. Rejected for
  now; a later ADR may add them.

## Consequences

- **Positive:** the human element at near-zero art cost; no skinned-character pipeline needed.
- **Negative:** the cockpit must be composed so that empty seats are never in view; surface activity is limited
  to the vehicle.
