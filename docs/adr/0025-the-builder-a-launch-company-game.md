# ADR-0025: The game is a launch-company builder; flights are watched, not piloted

- **Status:** Accepted (direction) — 2026-11-29. To be confirmed or reversed by the year-one prototype (Sprint 7–8).
- **Supersedes:** the "sandbox first" pillar and the "career, contracts and currency out of scope" line of the game
  design spec. Reopens docking (ADR-0023) for a later sprint, always automatic.

## Context

The GM played the complete flight slice (Earth → Moon → Earth) and found that **watching missions is fun and
operating them by hand is not**. A design team produced three concepts over two rounds, each red-teamed. A
risk-and-testing "programme director" game was rejected as unexciting; a pure builder was judged "a pretty map with
a lot of spectating". The GM chose the hybrid and approved it after a mock-up of its screens.

## Decision

Spatium becomes a **builder**: the player runs a launch company, designs rockets, wins each new frontier with a
challenge flight that is watched live, and turns proven flights into routes on a network they shape, against rivals
that act on the same map. The concept is `docs/specs/2026-11-25-company-game-concept.md`.

- The simulation stays the truth: payloads, windows, margins and outcomes come from it.
- Company flights are flown by programs and a mission director; the player never pilots them.
  Hand-flying and the existing sandbox remain as a separate **Test Range**.
- Company rules live in a new pure assembly, `Spatium.Company`, which sees the flight simulation only through a
  narrow contract (prove a design on a mission; where an asset is at a time; when the next window is; what a design
  costs). Core never references it.
- Persistent assets are light records propagated analytically; a full vehicle exists only while flown or watched.

## Consequences

- The pilot's HUD, manual controls and manoeuvre-planning UI are no longer the main game; their read models feed the
  watch view and the board.
- New work before the game exists: a shipped headless world and ascent runner, an ascent that flies arbitrary
  designs (a per-design trim search — spike 2026-11-28: 25 of 25 flyable designs fly with it, 3–6 without), Prove,
  the company layer, the board.
- If the prototype does not hold the GM's interest, fall back to challenge flights with a light company (same
  foundations), and supersede this ADR.
