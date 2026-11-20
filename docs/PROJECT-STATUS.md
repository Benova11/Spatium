# Spatium — Project Status

> **Living document.** The single source of truth for where development stands. Update it whenever a phase,
> milestone or task changes state, and add a dated Activity Log entry. It carries only what is **currently true**;
> finished work moves to `docs/archive/`, rationale lives in ADRs. Size budget: `tools/docs/check-doc-budget.sh`.

- **Last updated:** 2026-11-20
- **Current phase:** Phase 0 — Project setup ✅ → **next: game design**
- **Current plan:** none open (the first sprint is planned after the design session; board rules in `docs/plans/README.md`)
- **Current focus:** Turn the [vision seed](specs/2026-11-20-spatium-vision-seed.md) into a vision/design spec,
  answering its §"Questions for the design session".
- **Overall health:** 🟢 Project skeleton compiles; boot → sandbox flow wired; HDRP assigned; gauntlet runs.

---

## Start here — resuming work

**Always:** this file. Then, only what the task needs:

| If you are… | Read |
|---|---|
| writing or reviewing any C# | `docs/architecture/spatium-architecture-rules.md` — via the `spatium-architecture` skill |
| questioning scope or design | `docs/specs/2026-11-20-spatium-vision-seed.md` (until the design spec exists) |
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
  `tools/art/set-meshy-key.sh`; skills `spatium-architecture`, `gauntlet`, `producer`; agents `unity-reviewer`,
  `astrodynamicist`, `mission-runner`, `ux-designer`; Unity MCP, Blender MCP, Meshy MCP registered locally;
  official Unity plugin enabled; `unity` CLI on PATH.

## Open items

| # | Item | Notes |
|---|------|-------|
| 1 | **Game design spec** | Next. Answers the seed's ten questions; will produce ADRs (setting, crew, construction model, realism dials). |
| 2 | Mood references | Astra mood boards (GM decision 2026-11-20): `tools/art/mood_generate.sh`, prompts in `art-source/reference/mood/prompts/`. Frames need Ben's verdict. |
| 3 | Technical spikes before the slice | (a) Core ↔ local PhysX boundary (ADR-0011); (b) three render layers in HDRP on Metal (ADR-0012). |
| 4 | Windows build module | Only Mac standalone is installed; ADR-0004 targets Windows too. Install via Unity Hub. |
| 5 | HDRP Wizard | Run Window → Rendering → HDRP Wizard once interactively and fix anything it flags. |
| 6 | Blender | 5.2.2 LTS installed at `/Applications/Blender.app` (not on PATH — call `/Applications/Blender.app/Contents/MacOS/Blender`). The gate script itself is written with the first pilot part. |
| 7 | Meshy commercial-use rights | Confirm the plan's terms before shipping generated art. |
| 8 | Art style bible + first pilot part | After design: look, palette, standard diameters, prompt kit, scale anchor; the gate script. |
| 9 | First Play check | Open `Boot.unity`, press Play: expect boot → `Scenes/Sandbox` loads. Not yet run interactively. The Sandbox camera/light are built-in defaults without HDRP data — expect a dim or black frame until the scene is lit. |
| 10 | `IAssetService` refcount | Shared handle per address has no reference counting (reviewer #8); add before a second consumer shares an address. |
| 11 | First player build | Pin graphics APIs (Metal / DX12), check IL2CPP stripping (`link.xml` for VContainer/MessagePipe). |
| 12 | Git | Repo initialised with LFS and hooks; nothing committed, no remote, no `development` branch yet. |

## Activity Log

- **2026-11-20** — Mood board v1: four Astra frames in `art-source/reference/mood/` (launch at dusk, orbit limb,
  lander on the surface, cockpit instruments), prompts alongside. Awaiting Ben's verdict. The launch vehicle
  resembles existing commercial rockets — mood only, not a design to copy.
- **2026-11-20** — Phase 0: project created from Pond's setup template (docs, ADR process, SOLID rules, tooling,
  art pipeline, studio model), re-aimed at a desktop HDRP space-flight sim. ADRs 0001–0015 accepted. Headless
  scaffold ran clean; gauntlet gates 1–3 green (7 guards, 25 tests); reviewer pass APPROVE WITH NITS, findings 1–7,
  9, 10 fixed.
