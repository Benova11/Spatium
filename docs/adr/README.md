# Architecture Decision Records (ADRs)

Significant, hard-to-reverse decisions — architecture, tooling, platform, major design direction — and why.

## When to write one

When someone might later ask *"why did we do it this way?"* and the answer matters: a framework or tool choice,
an architectural constraint, platform/monetisation direction, a major design-structure decision. Not for
routine, easily reversed choices.

## Format & lifecycle

- One file per decision: `NNNN-short-title.md`; numbers are never reused. Use `template.md`.
- Append-only once **Accepted**. A changed decision gets a new ADR that **supersedes** the old one; update the
  old one's status and link.
- Status: **Proposed**, **Accepted**, **Superseded by [ADR-XXXX]**, **Deprecated**.

## Index

| ADR | Title | Status |
|-----|-------|--------|
| [0001](0001-record-architecture-decisions.md) | Record architecture decisions | Accepted |
| [0002](0002-interface-first-solid-architecture.md) | Interface-first SOLID architecture for all systems | Accepted |
| [0003](0003-vcontainer-messagepipe-unitask.md) | VContainer, MessagePipe and UniTask as the core runtime stack | Accepted |
| [0004](0004-desktop-first-macos-and-windows.md) | Desktop first: macOS and Windows | Accepted |
| [0005](0005-wrap-external-dependencies.md) | Wrap all external dependencies behind interfaces | Accepted |
| [0006](0006-unity-6-6-engine-and-hdrp.md) | Unity 6.6 (6000.6.7f1) with HDRP | Accepted |
| [0007](0007-editor-tooling-mcp-cli-and-plugin.md) | Editor tooling: Unity MCP bridge, Unity CLI and the official Unity plugin | Accepted |
| [0008](0008-ai-assisted-art-pipeline.md) | AI-assisted art pipeline — Astra → Meshy → Blender → Unity | Accepted |
| [0009](0009-agent-division-of-labour.md) | Division of labour between Claude and Codex/Astra | Accepted |
| [0010](0010-audio-sourcing-and-pipeline.md) | Audio sourcing and pipeline | Accepted |
| [0011](0011-pure-double-precision-simulation-on-a-simulation-clock.md) | The simulation is pure, double precision, and stepped on its own clock | Accepted |
| [0012](0012-floating-origin-and-layered-scale-spaces.md) | Floating origin and layered scale spaces for rendering | Accepted |
| [0013](0013-gravity-model-behind-an-interface.md) | The gravity model sits behind an interface — patched conics first, n-body later | Accepted |
| [0014](0014-burst-implementations-behind-core-contracts.md) | Fast paths are Burst/Jobs implementations behind Core contracts — no ECS for now | Accepted |
| [0015](0015-studio-model-gm-producer-agent-team.md) | Studio model — Ben as GM, Claude as producer, a small agent team | Accepted |
| [0016](0016-real-solar-system-at-true-scale.md) | The real Solar System at true scale | Accepted |
| [0017](0017-implied-crew-no-characters.md) | Crew is implied — no characters are modelled | Accepted |
| [0018](0018-rigid-vehicles-with-computed-loads.md) | Vehicles are rigid bodies with computed structural loads | Accepted |
| [0019](0019-premium-early-access.md) | Premium game, released in early access | Accepted |
| [0020](0020-vehicle-contact-in-core.md) | Vehicle–ground contact is computed in Core; no PhysX for vehicles in the slice | Accepted |
| [0021](0021-planets-through-the-hdrp-sky.md) | The dominant planet is rendered by HDRP's physically based sky with our own planet shader | Accepted |
| [0022](0022-ui-toolkit.md) | The UI is UI Toolkit | Accepted |
| [0023](0023-single-launch-lunar-mission-on-a-9m-super-heavy.md) | The slice's Moon mission is single-launch on a 9 m super-heavy launcher | Accepted (flagged for GM) |
| [0024](0024-the-moon-terrain-patches-and-regolith.md) | The Moon: terrain patches from the Core height field, a regolith shader, detail in the shader only | Accepted |
| [0025](0025-the-builder-a-launch-company-game.md) | The game is a launch-company builder; flights are watched, not piloted; company rules in a pure `Spatium.Company` | Accepted (direction) |
