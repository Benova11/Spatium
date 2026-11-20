# ADR-0007: Editor tooling: Unity MCP bridge, Unity CLI and the official Unity plugin

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ben
- **Related:** Pond ADR-0007, Riser ADR-0007 and ADR-0009, `CLAUDE.md`

## Context

Agents need to inspect and wire a live editor, and to build and test headlessly. Riser and Pond settled this
split: the AnkleBreaker Unity MCP bridge for live-editor work, Unity's CLI for headless build/test, and Unity's
official Claude plugin for skills.

## Decision

We will use the same split:

- **Live editor** (scenes, components, references, play mode, console) → the `unity_*` MCP tools from the
  AnkleBreaker bridge (`com.anklebreaker.unity-mcp` package; server registered at local scope in `~/.claude.json`).
- **Headless build/test/diagnostics** → the `unity` CLI (host-installed). `tools/gauntlet/gauntlet.sh` uses it.
- **Skills** → Unity's official plugin `unity@unity-agent-plugin`, installed at local scope for this project.
- We will **not** run `unity pipeline install`, `unity auth login` or `unity mcp configure`, and will not add
  `com.unity.pipeline` to the manifest. `CLAUDE.md` overrides the plugin's `unity-cli` skill on this.

## Alternatives considered

- **Unity CLI for everything** — loses typed wiring and undo tools; rejected (see Riser ADR-0009).

## Consequences

- **Positive:** proven setup, shared with Riser and Pond.
- **Negative:** host-level setup is not in the repo; a new machine needs it redone (see
  `docs/specs/2026-11-20-art-asset-pipeline.md` §6 and this ADR).
