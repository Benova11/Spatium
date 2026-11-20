# ADR-0008: AI-assisted art pipeline — Astra → Meshy → Blender → Unity

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** `docs/specs/2026-11-20-art-asset-pipeline.md`, Riser ADR-0013, Pond ADR-0008, [ADR-0009](0009-agent-division-of-labour.md)

## Context

Spatium needs a large library of hard-surface art — vehicle parts (tanks, engines, capsules, decouplers, landing
gear, structure), launch facilities, surface props — at a high visual bar, with no artist on the team. Riser
proved a generative pipeline for hard-surface parts whose main job is style lock, with Blender as a mandatory,
scripted gate. Planets, atmospheres, clouds and terrain are **not** this pipeline: they are procedural and
shader-driven.

## Decision

We will produce 3D art through the fixed pipeline **Astra (2D reference) → Meshy (image-to-3D) → Blender (the
gate) → Unity (Addressables)**. No mesh enters `Assets/` without passing the headless gate script in
`tools/blender/`. **Asset sources are restricted to our own generated output plus Poly Haven (CC0)** — no
Sketchfab, Poly Pizza, Hyper3D Rodin or Hunyuan3D. Real-world data that is public domain (NASA imagery and
elevation data) is allowed with a provenance entry. Every shipped asset carries a provenance entry. Operational
detail (budgets, naming, attach nodes, LODs) lives in the pipeline spec.

## Alternatives considered

- **Hand-model everything** — fallback per asset only.
- **Meshy straight into Unity** — inconsistent scale, pivots and materials; parts would not snap together. Rejected.
- **Asset Store spacecraft packs** — fast, but off-style, licence-mixed and not modular to our attach-node rules.
  Rejected unless a later ADR allows one.

## Consequences

- **Positive:** a solo-viable route to a large, consistent, modular parts library.
- **Negative:** Meshy commercial rights depend on the plan — confirm before shipping; generated hard-surface
  meshes need real cleanup to meet a "high-end" bar (bevels, panel lines, clean normals), so the gate and the
  shared material library carry much of the look.
- **Follow-ups:** style bible, the Spatium gate script, first pilot part end-to-end.
