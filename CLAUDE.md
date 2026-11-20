# Spatium

Solo Unity **desktop** project (macOS first, [ADR-0004](docs/adr/0004-desktop-first-macos-and-windows.md)): a
**space-flight sandbox simulation**. Assemble a vehicle from parts, launch from Earth, fly to the Moon and back in
the **real Solar System at true scale** — honest physics, photoreal visuals, a serious tone. Sandbox first;
premium early access. Design: `docs/specs/2026-11-20-spatium-game-design.md` (ADRs 0016–0019: real Solar System,
implied crew, rigid vehicles with computed loads, premium EA).

Core facts that shape the code:

- **The simulation is the product, and it is pure.** Rules live in `Spatium.Core` as pure, `double`-precision,
  SI-unit steps over serializable state, advanced in fixed steps by one `SimulationCoordinator` on
  `ISimulationClock` — time warp is the same step ([ADR-0011](docs/adr/0011-pure-double-precision-simulation-on-a-simulation-clock.md)).
- **The Unity scene is a `float` window onto a `double` world:** floating origin + local / scaled / sky layers
  ([ADR-0012](docs/adr/0012-floating-origin-and-layered-scale-spaces.md)). PhysX is local and never owns an orbit.
- **Gravity is swappable:** patched conics now, n-body later, behind `IGravityModel`
  ([ADR-0013](docs/adr/0013-gravity-model-behind-an-interface.md)). Fast paths are Burst implementations of Core
  contracts with parity tests; no ECS ([ADR-0014](docs/adr/0014-burst-implementations-behind-core-contracts.md)).
- **A vehicle is one rigid body** with analytically computed connection loads — no joints, no wobble
  ([ADR-0018](docs/adr/0018-rigid-vehicles-with-computed-loads.md)). **No netcode.** Single player.

## Architecture rules (read before writing any C#/Unity code)

Strict **interface-first SOLID**. **Before designing, scaffolding or writing C#, invoke the `spatium-architecture`
skill** (or read `docs/architecture/spatium-architecture-rules.md`). That doc is canonical and non-negotiable.

Stack: Unity `6000.6.7f1` + **HDRP** (VFX Graph, Shader Graph), VContainer (DI), MessagePipe (channels), UniTask
(async), Addressables (via `IAssetService`), Input System (via input wrappers, when they land), Cinemachine,
Newtonsoft (save), Burst/Collections/Mathematics (engine-side fast paths only). Passive Controllers↔Views,
commands for init, state machines for flow, factories + pools, ScriptableObjects for definitions and tunables.

## Development process

- **Studio model ([ADR-0015](docs/adr/0015-studio-model-gm-producer-agent-team.md)):** Ben is GM (decisions and
  verdicts), Claude is producer — invoke the **`producer`** skill to plan a sprint, brief and dispatch agents
  (`astrodynamicist`, `mission-runner`, `ux-designer`, `unity-reviewer`, engineers in worktrees, Codex/Astra for
  2D art) and keep the board in `docs/plans/` true. Parallel work only off-editor; editor work is serial.
- **Branches:** `main` = releasable; **`development` = integration** — every task branches from it
  (`sprint<N>/t<M>-<name>`) and merges back after the gauntlet; `main` is updated from `development` at sprint end.
- **Status doc:** `docs/PROJECT-STATUS.md` is the living source of truth. Read it at the start of work; update it
  with a dated Activity Log entry when a phase/milestone/task changes. It carries **only what is currently true** —
  finished work moves to `docs/archive/`, rationale goes in an ADR. Doc budgets are enforced by
  `tools/docs/check-doc-budget.sh`; trim, don't raise the ceiling.
- **Read on demand.** Only the status doc every session. The architecture rules before any C#; specs/ADRs when scope
  or a settled decision is in question.
- **Every build step passes the `/gauntlet` skill** before it counts as done (compile, architecture guards, unit
  tests, `unity-reviewer`, simulation guards, feel verdict, status doc) — run **once per batch** of tasks that land
  together. It runs headlessly and needs the editor closed. **Essential tests only** (rules §12): rules,
  invariants, parity, save round trips, real bugs — asserted against analytic results, not the code's own output.
- **ADRs:** significant, hard-to-reverse decisions go in `docs/adr/` (see its README). Don't re-litigate them;
  supersede with a new ADR.
- **Editor tooling is split by job** ([ADR-0007](docs/adr/0007-editor-tooling-mcp-cli-and-plugin.md)). Live-editor
  work goes through the `unity_*` MCP tools. The `unity` CLI is for headless build/test/diagnostics only. **Do not run
  `unity pipeline install`, `unity auth login` or `unity mcp configure`**, and do not add `com.unity.pipeline` to
  `Packages/manifest.json` — this overrides the Unity plugin's `unity-cli` skill.
- Re-runnable project scaffold: **Spatium / Setup / Set up project** (`SpatiumProjectSetup`), also headless via
  `-executeMethod Spatium.EditorTools.Setup.SpatiumProjectSetup.Run`.

## Art & assets

Hard-surface art (vehicle parts, facilities, props): **Astra (2D reference) → Meshy (image-to-3D) → Blender (the
gate) → Unity (Addressables)** ([ADR-0008](docs/adr/0008-ai-assisted-art-pipeline.md); detail in
`docs/specs/2026-11-20-art-asset-pipeline.md`). **No mesh reaches `Assets/` without passing the headless Blender
gate** in `tools/blender/`. Planets, atmospheres, clouds and terrain are procedural/shader work, not this
pipeline. Sources: our own generated output, **Poly Haven (CC0)** and public-domain agency data (NASA) only — not
Sketchfab, Poly Pizza, Hyper3D Rodin or Hunyuan3D, even though the Blender MCP exposes them. Audio:
Sonniss/bought libraries, ElevenLabs (paid), CC0 or NASA public domain → `tools/audio/` gate →
`Assets/_Project/Audio/`, with provenance ([ADR-0010](docs/adr/0010-audio-sourcing-and-pipeline.md)).
The Blender and Meshy MCP servers stay disabled outside art sessions. **Never echo an API key into a transcript.**

## Who does what — Claude vs. Codex/Astra

[ADR-0009](docs/adr/0009-agent-division-of-labour.md): **Claude** owns code, architecture, repo/build/test,
documentation and **all editor work** (`unity_*` MCP), including the look (lighting, sky, materials, VFX, camera),
judged by Game-view captures sent to Ben. **Codex/Astra** owns all 2D image generation.
**Never two agents in the editor at once**; save and commit at handover. The status doc, ADRs and specs are the
handover channel. C# from Codex passes `unity-reviewer` before it lands.

## Unity plugin skills

Use the `unity:*` skills (official `unity-agent-plugin`) whenever a task matches one — load before doing the work.
Spatium's rules win on conflict: the ADR-0007 override stands, `spatium-architecture` governs any C# a skill
produces, and `unity:new-unity-project` does not apply to this existing project.

## Reviewing code

Use the **`unity-reviewer`** agent to review Unity/C# changes against these rules before merging.
