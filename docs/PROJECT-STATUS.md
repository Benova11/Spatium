# Spatium — Project Status

> **Living document.** The single source of truth for where development stands. Update it whenever a phase,
> milestone or task changes state, and add a dated Activity Log entry. It carries only what is **currently true**;
> finished work moves to `docs/archive/`, rationale lives in ADRs. Size budget: `tools/docs/check-doc-budget.sh`.

- **Last updated:** 2026-11-20
- **Current phase:** Phase 1 — Game design ✅ (v1) → **next: Sprint 1 plan (milestone M1 — Orbit)**
- **Current plan:** none open (the first sprint is planned after the design session; board rules in `docs/plans/README.md`)
- **Current focus:** Plan Sprint 1 with the `producer` skill: milestone **M1 — Orbit** of the
  [game design](specs/2026-11-20-spatium-game-design.md) §9, starting with the two technical spikes (open item 2).
- **Overall health:** 🟢 Project skeleton compiles; boot → sandbox flow wired; HDRP assigned; gauntlet runs.

---

## Start here — resuming work

**Always:** this file. Then, only what the task needs:

| If you are… | Read |
|---|---|
| writing or reviewing any C# | `docs/architecture/spatium-architecture-rules.md` — via the `spatium-architecture` skill |
| questioning scope or design | `docs/specs/2026-11-20-spatium-game-design.md` (ADRs 0016–0019) |
| planning or dispatching work | the `producer` skill + [ADR-0015](adr/0015-studio-model-gm-producer-agent-team.md) |
| doing art or audio work | `docs/specs/2026-11-20-art-asset-pipeline.md` + [ADR-0008](adr/0008-ai-assisted-art-pipeline.md) / [ADR-0010](adr/0010-audio-sourcing-and-pipeline.md) |
| about to re-open a settled decision | `docs/adr/README.md`, then the ADR |
| looking for how something got this way | `docs/archive/activity-log.md` |

## What exists

- **Unity `6000.6.7f1`**, HDRP 17.6 (`Settings/SpatiumHDRP.asset` on graphics + every quality level; global
  settings in `Assets/HDRPDefaultResources/`), linear colour, Input System active, Standalone IL2CPP, id
  `com.benefrat.spatium`. Packages: VContainer, MessagePipe, UniTask, Addressables, Cinemachine, Input System,
  Newtonsoft, VFX Graph, Shader Graph, Burst, Collections, Mathematics, Test Framework, AnkleBreaker Unity MCP.
- **Assemblies:** `Spatium.Core` (pure) ← `Spatium.Services` ← `Spatium.Gameplay` ← `Spatium.UI` / `Spatium.Meta`
  / `Spatium.Platform` ← `Spatium.App`; `Spatium.EditorTools`; `Spatium.Tests.EditMode` / `.PlayMode`.
- **Boot:** `RootLifetimeScope` prefab (preloaded via `VContainerSettings`) → `ApplicationController` →
  `InitializeCommand` [`InitAssetServiceCommand`, `BuildGameFlowCommand`] → `GameFlowService` loads the addressable
  `Scenes/Sandbox` → `SandboxFlowState`. `Sandbox.unity` holds an empty `SandboxLifetimeScope`.
- **Services:** `IAssetService` (+ `IAssetServiceInitializer`), `ITimeProvider` (frame time), `ILogService`,
  `IRuntimeEnvironment`, generic `StateMachine<TState>` (consumer / registry / tickable roles) + manager, commands.
  Game flow: `GameFlowStateMachine`. **Core:** `RandomStreams` (PCG32, serializable).
- **Not built yet (by design):** everything in rules §11 — math types, frames, `ISimulationClock`,
  `SimulationCoordinator`, `IGravityModel`, `IFloatingOrigin`. They arrive with the first sprint.
- **Tests:** `ArchitectureGuardTests`, unit tests for `Pcg32`, `RandomStreams` (+ serialization), `StateMachine`,
  `StateMachineManager`, `InitializeCommand`.
- **Tooling:** `tools/gauntlet/gauntlet.sh`, `tools/docs/check-doc-budget.sh`, `tools/git/` (LFS pre-commit),
  `tools/art/set-meshy-key.sh`, `tools/art/mood_generate.sh`; Blender 5.2.2 LTS at
  `/Applications/Blender.app` (not on PATH); skills `spatium-architecture`, `gauntlet`, `producer`; agents `unity-reviewer`,
  `astrodynamicist`, `mission-runner`, `ux-designer`; Unity MCP, Blender MCP, Meshy MCP registered locally;
  official Unity plugin enabled; `unity` CLI on PATH.

## Open items

| # | Item | Notes |
|---|------|-------|
| 1 | **Sprint 1 plan — M1 Orbit** | Next. A pre-assembled vehicle on a true-scale Earth: launch, orbit, map, time warp. Needs GM approval before dispatch. Design spec §13 lists the open design questions (name, launch site, frame-rate target, store). |
| 2 | Technical spikes before the slice | (a) Core ↔ local PhysX boundary (ADR-0011); (b) three render layers in HDRP on Metal (ADR-0012). |
| 3 | Windows build module | Deferred by the GM (2026-11-20): not needed now. Install via Unity Hub before the first Windows build (ADR-0004). |
| 4 | Meshy commercial-use rights | Still unverified — Riser ADR-0013 records the same open question (Pro plan gives API access; commercial terms never confirmed). Generated assets are prototype-only until Ben confirms on meshy.ai and the terms are archived. |
| 5 | Art style bible + first pilot part | After design, from the approved mood board: look, palette, standard diameters, prompt kit, scale anchor; the gate script. |
| 6 | `IAssetService` refcount | Shared handle per address has no reference counting (reviewer #8); add before a second consumer shares an address. |
| 7 | First player build | Pin graphics APIs (Metal / DX12), check IL2CPP stripping (`link.xml` for VContainer/MessagePipe). |

## Activity Log

- **2026-11-20** — Phase 1: design session with the GM → game design v1 and ADRs 0016–0019. Real Solar System at
  true scale; near-future hardware; implied crew; part-by-part assembly; rigid vehicles with computed loads;
  manual flight plus guidance assists; external/map/cockpit views; visual planning tools; first slice Earth →
  Moon → Earth in six milestones with atmosphere, engine realism, re-entry, life support and comms; premium EA.
- **2026-11-20** — GM: mood board v1 **approved** (photoreal, grounded) — the reference for the style bible. HDRP
  Wizard run and first Play check done by Ben in the editor. Windows build deferred. Repo pushed to
  `Benova11/Spatium` (private).
- **2026-11-20** — Mood board v1: four Astra frames in `art-source/reference/mood/` (launch at dusk, orbit limb,
  lander on the surface, cockpit instruments), prompts alongside. The launch vehicle
  resembles existing commercial rockets — mood only, not a design to copy.
- **2026-11-20** — Phase 0: project created from Pond's setup template (docs, ADR process, SOLID rules, tooling,
  art pipeline, studio model), re-aimed at a desktop HDRP space-flight sim. ADRs 0001–0015 accepted. Headless
  scaffold ran clean; gauntlet gates 1–3 green (7 guards, 25 tests); reviewer pass APPROVE WITH NITS, findings 1–7,
  9, 10 fixed.
