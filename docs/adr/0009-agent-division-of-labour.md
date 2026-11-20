# ADR-0009: Division of labour between Claude and Codex/Astra

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Riser ADR-0014, Pond ADR-0009 as amended by Pond ADR-0020, [ADR-0008](0008-ai-assisted-art-pipeline.md), [ADR-0015](0015-studio-model-gm-producer-agent-team.md)

## Context

Two agent families work on Spatium. They share no context and cannot both edit Unity scenes safely (scene YAML
does not merge). Pond learned that Codex has no Unity MCP and cannot drive the editor, so splitting editor work
between agents only added handovers.

## Decision

- **Claude** owns code, architecture, repo/build/test, documentation, headless build/test via the `unity` CLI and
  **all editor work** via the `unity_*` MCP tools — structural and the look (lighting, sky, materials, VFX,
  camera feel). Every look iteration is a Play-mode Game-view capture judged against the references in
  `art-source/reference/` and sent to Ben, who gives the verdict.
- **Codex/Astra** owns all 2D image generation: concept art, reference sheets, textures, UI art.
- **Never two agents in the editor at once**; save and commit at handover. The handover channel is
  `docs/PROJECT-STATUS.md`, the ADRs and the specs. Ben's explicit assignment overrides the default split; C#
  from Codex passes `unity-reviewer` before it lands.

## Alternatives considered

- **Codex/Astra does perceptual editor work** (Pond's first split) — failed in practice; rejected.
- **One agent does everything** — loses Astra's image generation. Rejected.

## Consequences

- **Positive:** one owner for the look end to end; screenshots reach Ben every iteration.
- **Negative:** Claude's eye is the first judge of the look; Ben's verdict remains the gate.
