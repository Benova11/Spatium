# Spatium

Spatium is a solo Unity **desktop** project (macOS + Windows, HDRP): a space-flight sandbox simulation — build
vehicles, launch, orbit, transfer and land across a true-scale system, with realistic physics, high-end visuals
and a grounded, awe-inspiring tone. Design: `docs/specs/2026-11-20-spatium-game-design.md` (real Solar System at true scale; Earth → Moon → Earth first slice).

## Start every task

Read `docs/PROJECT-STATUS.md` first; it is the source of truth for phase, focus, task state and handover notes.
Update it with a dated Activity Log entry when a phase, milestone or task status changes. Honor the ADRs in
`docs/adr/`; record significant hard-to-reverse decisions there instead of silently changing direction.

## Architecture

Before planning, writing, refactoring or reviewing C#/Unity code, load `.agents/skills/spatium-architecture/SKILL.md`
and read `docs/architecture/spatium-architecture-rules.md` (canonical). Interface-first SOLID for every system,
VContainer DI, MessagePipe channels, UniTask, Addressables through `IAssetService`, passive Controllers/Views,
commands for init, state machines for flow, factories + pools, ScriptableObjects for config. The simulation is
pure `double`-precision C# in `Spatium.Core`, stepped by one `SimulationCoordinator` on `ISimulationClock`, and
unit tested against analytic results. Scene positions come only from `IFloatingOrigin`.

## Development workflow

- A build step is complete only after the gauntlet passes (`.claude/skills/gauntlet/SKILL.md`,
  `tools/gauntlet/gauntlet.sh`). It runs headlessly and needs the Unity Editor closed.
- Unity/C# diffs get a `unity-reviewer` pass before merging.
- Live editor work uses the Unity MCP tools; the `unity` CLI is for headless build/test only. Never run
  `unity pipeline install`, `unity auth login` or `unity mcp configure`; never add `com.unity.pipeline`.

## Art and assets

ADR-0008 and `docs/specs/2026-11-20-art-asset-pipeline.md`: Astra reference → Meshy image-to-3D → Blender gate →
Unity Addressables, for hard-surface art. No mesh enters `Assets/` before the headless gate in `tools/blender/`
passes. Sources are our own generated work, Poly Haven CC0 and public-domain agency data only. Every Astra image
follows the style bible in `art-source/style/` once it exists; save each prompt verbatim beside its output.

## Agent coordination

ADR-0009 and ADR-0015: Spatium runs as a studio — Ben is GM, Claude is producer. Codex/Astra is the art
department and owns 2D image generation; tasks arrive as written briefs from the sprint plan in `docs/plans/`;
report back in the brief's "Deliver" terms. Claude owns code, architecture, build/test, docs and all editor work.
Ben's explicit assignment overrides the split. Only one agent in the editor at a time; save and commit at handover.
