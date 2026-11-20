# ADR-0023: The slice's Moon mission is single-launch on a 9 m super-heavy launcher

- **Status:** Accepted (producer, under the GM's standing approval of 2026-11-20) — **flagged for the GM: this is the
  largest scope decision since the design session; overturn it freely**
- **Date:** 2026-11-20
- **Related:** design §9, §12 (no docking); [reference mission spec](../specs/2026-11-21-reference-mission-and-catalogue.md);
  [ADR-0016](0016-real-solar-system-at-true-scale.md)

## Context

The slice must fly Earth → Moon landing → return in the real Solar System at true scale, and docking is out of
scope. Without rendezvous the craft that returns must itself land and take off, so about 68 t goes through the
trans-lunar burn and 215 t must reach low Earth orbit — the reason Apollo chose lunar-orbit rendezvous. LV-1
(12 t to orbit) is twenty times too small; clusters of its 3.7 m stages cannot reach orbit with that payload.

## Decision

Fly it as designed, on a vehicle sized by the physics: **"LV-9", a three-stage methalox super-heavy** (about
6,400 t at lift-off, ~169 m tall, 34 + 7 engines of one new 2.6 MN type on a **new 9.0 m standard diameter**, the
existing 3.7 m upper stage as its third stage), carrying a 2-crew 2.5 m capsule, a service/return stage and a
descent stage on a free-return to a 100 km lunar orbit. The catalogue grows to about 25 parts as listed in the
spec. LV-1 stays as the small launcher players learn on.

## Alternatives considered

- **Allow docking (lunar-orbit rendezvous)** — about 35 % less mass, but it is a whole feature set (rendezvous
  guidance, docking contact, two-vehicle control) the GM put out of scope. Still the natural first addition later.
- **Hydrolox upper stages** — about 30 % less mass; adds a propellant family, boil-off questions and new engines.
- **Direct descent and direct return** — 14 % less mass, but skips lunar orbit and teaches less; kept as a player
  variation.
- **Shrink the Solar System or the Δv** — contradicts ADR-0016 and pillar 1. Rejected.

## Consequences

- **Positive:** the mission is honest; the launcher is the kind of vehicle the era is actually building, and it
  is a spectacle; one engine type serves two stages; LV-1's parts are reused on top.
- **Negative:** about 16 new parts (five of them 9 m class), a taller pad and tower, 34 plumes at lift-off to
  keep fast, a tall landed stack that makes touchdown demanding, and thin launcher margin until the mission
  runner has flown it (add a twelfth first-stage tank if it measures under 0.25 km/s).
