# Sprint 3 — Assembly (M3)

2026-11-20 → · **Goal:** the player builds a vehicle part by part in an assembly hall, sees what it can do before
committing, saves it as a craft file, launches it, and can come back to change it.
**GM approval:** standing (2026-11-20). Specs: `docs/ux/2026-11-21-vehicle-assembly.md`,
`docs/specs/2026-11-21-reference-mission-and-catalogue.md`, ADR-0023.

## Goal and done-when (gate 6)

1. Open the stock LV-1 as a copy, change it (swap a tank, add a part), watch Δv / TWR / the checklist respond,
   save it, launch it, fly it, revert to assembly.
2. Build a vehicle from an empty hall with the catalogue: stack parts, engine clusters on a mount, radial symmetry.
3. Staging is editable and the checks catch the classic mistakes; a vehicle that cannot fly cannot be launched,
   and the reason is stated.
4. The stock lunar mission vehicle (LV-9 + spacecraft) loads, passes its checklist and reaches orbit under the
   ascent program.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Core + Meta: assembly model (edit operations, undo/redo, symmetry, auto-staging), validity checklist, engineering read-outs for a blueprint (per-stage mass/Δv/TWR/burn time under a chosen condition, centres of mass/thrust/pressure, predicted connection loads at reference cases), craft-file format and service | engineer (opus) | in progress | | interfaces frozen in its first commit |
| T2 | Engine: assembly scene and scope, game-flow states (entry screen → assembly → launch → flight → revert to assembly), hall environment, assembly camera, part ghost/snap interaction | engineer (opus) | in progress | | interaction wiring against T1's interfaces follows |
| T3 | UI: assembly screen per the UX spec (catalogue, stage stack, read-outs, checklist, part panel, overlays, craft files, entry screen) | engineer (opus) | todo | | after T1; with T2 |
| T4 | Art batch 2: 9 m launcher family, spacecraft, tall pad | engineer (opus) | merged | | 19 parts, all pass the validator; imported as addressable prefabs. Open for T5: capsule top node is Ø1.25 (no 2.5 m plane at the apex); stage 2 uses 7 of the mount's 34 engine nodes (inner 4 + 3 of the 12-ring); `adapter_payload_3m7` top is 2.5 m but the spec stacks a 3.7 m decoupler on it; tower roof 198 m; the 9 m pad set is imported but not on the site until a vehicle selects its pad |
| T5 | Catalogue data for the new parts, stock vehicles (LV-9 + lunar stack), mission-runner check of LV-9's ascent; pad selection per vehicle | producer + engineer | todo | | after T4 parts land |
| T6 | Reviews, gauntlet, status | producer | todo | | |

## Decisions taken by the producer under the standing approval (GM may overturn)

- The UX spec's §15 recommendations (adapters required between diameters, 300-part limit, TWR < 1 blocks launch…).
- Stock vehicles ship read-only and open as copies; craft files store attachments by node, not positions.

## Log

- 2026-11-20 — Planned; T1, T2 dispatched; T4 already running.
- 2026-11-20 — From the Sprint 2 physics review, for T5: 9 m parts need authored structural limits (default rule breaks LV-9 at ignition); the 9 → 3.7 m adapter uses the frustum aero shape (T9); LV-9 needs its own ascent program.
- 2026-11-20 — T4 merged and imported. The importer put both pad sets on one site; the current facility is limited to the 3.7 m set until T5.
