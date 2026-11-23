# Sprint 6 — Living vehicle, and the slice made ready (M6)

2026-11-23 → · **Goal:** the First Slice is ready for the GM's hands-on review: the round trip is safe and legible to
fly by hand, its opening and its ending are at the mood board's bar, the vehicle lives (power, life support,
communications, attitude propellant), and a flight can be saved and resumed. **GM approval:** standing (2026-11-20).
Inputs: `docs/archive/reviews/2026-11-23-sprint-5-ux-gate.md`, the M6 systems brief
(`docs/specs/2026-11-24-m6-living-vehicle-brief.md`, in writing), Sprint 5's carried debts (its last Log line).

## Done-when (gate 6)

1. No single key press can end a mission; hints, next-event lines and burn read-outs are right at every milestone.
2. Losing the vehicle and finishing the mission each end on a screen that says what happened and what to do next.
3. The first 30 seconds give a goal, a launch window and a rocket kept in frame; pad, lift-off and ascent look like
   the dusk-launch mood frame.
4. Power, life support, communications and attitude propellant run through the whole mission with margins shown; a
   careless player can fail for a physical reason and is told why.
5. Quicksave and load at any point of the mission; a loaded flight continues identically.
6. The UX gate passes on a fresh `mission_round_trip`; a player build runs.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|---|---|---|---|---|
| T1 | UX gate fixes: staging confirm for any fuelled stage, hint triggers, next-event wording, burn block vs plan, lift-off stage row, map markers, bank formatter, vehicle-lost panel, splash moment and mission summary, PREP block, peaks/warp reason/chute rows, the first 30 seconds (mission button, pad window, launch camera framing) | engineer (opus) | in progress | | `sprint6/t1-ux-gate-fixes` |
| T2 | Look: pad environment and dusk launch, lift-off ground cloud and ascent plume, lunar near field and terminator (16-bit relief), splash, near-surface sea, shield glow | engineer (opus) | in progress | | `sprint6/t2-opening-look` |
| T3 | UX spec for the living vehicle: power, life support, comms and RCS read-outs, alerts and failure wording, quicksave/load, settings | ux-designer | todo | | after the systems brief |
| T4 | Core: electrical power, life support, communications and signal delay, attitude propellant — warp-safe, with depletion events | engineer (opus) | todo | | after the brief (astrodynamicist) |
| T5 | Save and load: file format with versioning, round trips at named mission points, quicksave/quickload | engineer (opus) | todo | | after T4's state |
| T6 | UI for T4/T5 per T3; settings screen (reduce motion, cockpit overlay, key names) | engineer (opus) | todo | | |
| T7 | Player build: IL2CPP `link.xml`, shader stripping, Addressables analysis, a smoke run of `mission_round_trip` in the player; frame cost at 1440p | engineer (opus) | todo | | |
| T8 | Reviews (gate 4 on the sprint, astrodynamics on T4, UX gate re-run), audio pass by ear list for the GM, final captures, status | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- The UX gate's fixes come before the new systems: the slice must be safe to fly by hand first.
- HDRP stays through the slice (maintenance mode upstream); pipeline-specific code stays behind the renderer
  interfaces; a URP port spike is proposed after M6.

## Cut order if it runs long

Signal-delay gameplay → comms gating → thermal environment (default out) → settings beyond reduce-motion → 1440p
profiling. Never cut: the staging confirm, the vehicle-lost and summary screens, power and life-support depletion
with their warnings, save round-trip identity.

## Log

- 2026-11-23 — Planned from the UX gate and Sprint 5's debts. T1 and T2 dispatched; the systems brief and T3 follow.
