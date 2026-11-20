# Art Asset Pipeline — Spec

- **Date:** 2026-11-20
- **Status:** Living document. Conventions marked **binding** are binding; numbers are starting values to tune in a built player.
- **Decision:** [ADR-0008](../adr/0008-ai-assisted-art-pipeline.md), [ADR-0009](../adr/0009-agent-division-of-labour.md)
- **Origin:** adapted from Riser's hard-surface pipeline spec (`~/Unity/Riser/docs/specs/2026-09-20-art-asset-pipeline.md`)
  and Pond's, re-aimed at **modular spacecraft parts on desktop HDRP**.

> The ADR fixes the shape of the pipeline and the permitted sources. This doc says how to run it. **Art direction
> (how real, which era, palette) is not decided yet** — it comes out of the design session and lands in the style
> bible (§2.1). Everything below is direction-agnostic.

---

## 1. Two kinds of art

| Kind | Examples | How it is made |
|------|----------|----------------|
| **Authored meshes** | Vehicle parts, launch facilities, surface props, cockpit interiors | **This pipeline** (§1.1) |
| **Procedural / shader** | Planets, terrain, atmospheres, clouds, rings, stars, exhaust plumes, re-entry plasma | Code, Shader Graph, VFX Graph and data (elevation, albedo maps). Not Meshy. Specified with the rendering spikes. |

### 1.1 The mesh pipeline in one line

> **Astra (2D) → Meshy (image-to-3D) → Blender (the gate) → Unity (Addressables)**

| Stage | Tool | Produces | Lives in |
|-------|------|----------|----------|
| 1. Reference | **Astra** via Codex | Concept art, orthographic turnaround sheets, material boards, UI art | `art-source/reference/` |
| 2. Generate | **Meshy** (official MCP) | Raw GLB + PBR set, remeshed to budget | `art-source/raw/` |
| 3. Gate | **Blender** (headless script) | Spatium-legal FBX: scaled, pivoted, attach-noded, budgeted, LOD'd, material-mapped | `art-source/blend/` → `Assets/_Project/Art/` |
| 4. Consume | **Unity 6.6 / HDRP** | Addressable prefabs behind `IAssetService` | `Assets/_Project/Art/`, `Assets/_Project/Prefabs/` |

`art-source/` sits at the repo root, **outside** `Assets/`, so Unity never imports working files. Only gate output
crosses into `Assets/`. Reviewed renders go in `art-source/review/<topic>/<date>/` with a README.

### 1.2 Why the gate is not optional

- **Modularity.** Parts must snap together: exact diameters, attach nodes on exact planes, consistent axes. A
  generator gives none of that.
- **Consistency.** A vehicle is dozens of parts in one frame; one off-style tank breaks it. Style lock is the
  pipeline's main job.
- **The visual bar.** HDRP is unforgiving: generated meshes have soft edges, noisy normals and baked lighting.
  The gate enforces clean shading, real bevels and shared, physically plausible materials.
- **Scale honesty.** A part's dimensions feed the simulation (mass, volume, drag reference area) — the mesh and
  the definition must agree.

---

## 2. Stage 1 — Astra: 2D reference and style lock

**All 2D visual work is produced with Astra, driven by Codex** (ADR-0009). Iterate here; it is the cheap stage.

### 2.1 The style bible (`art-source/style/`) — **binding once written**

1. **`README.md`** — the look in words: era, realism level, wear, what is never done.
2. **`palette.md` + `palette.png`** — locked material and colour set (bare metals, thermal blankets, paint,
   insulation foam, markings).
3. **`prompt-kit.md`** — fixed preamble plus per-category suffixes (tank, engine, capsule, structure, lander
   gear, facility, prop). Prompts are committed so month-nine assets match month one.
4. **`scale-anchor/`** — one finished, gate-passed reference part that appears in every sheet for scale and style.

### 2.2 Reference sheet requirements

- **Orthographic** turnaround (front, side, top, three-quarter) on a plain neutral background; scale anchor in frame.
- Flat, even lighting — baked shadows become texture artefacts.
- Dimensions stated on the sheet (diameter, length) — they become the part definition.
- Real hardware is drawn from **public-domain references** (agency imagery); no manufacturer logos or trademarks.
- Save as `art-source/reference/<category>/<asset-id>/` with the prompt verbatim alongside.

---

## 3. Stage 2 — Meshy: image-to-3D only

One approved reference sheet → one raw mesh at budget. Not asked for variants or families.

- Defaults carried over from Riser's measured use: `meshy_multi_image_to_3d` for turnarounds; single-image with
  `smart-topology` where a single view suits; texture at **2K**, no `ultra_mode`; remesh to budget at generation.
  Re-check model pins against the installed MCP version before the first run and record them per asset.
- **Simple revolved or extruded forms (tanks, fairings, adapters, trusses) are authored procedurally in Blender**
  by script, not generated: they must be dimensionally exact and stretchable. Meshy is for complex forms —
  engines, capsules, landing gear, instruments, facility pieces.
- Raw output is committed to `art-source/raw/<category>/<asset-id>/` with generation parameters.
- `meshy_check_balance` before a production run.

> **Open — blocks shipping, not prototyping:** API access needs a Meshy Pro plan; commercial-use rights for the
> account's plan must be confirmed. Until then generated assets are **prototype-only**.

---

## 4. Stage 3 — Blender: the gate

An asset is a **Spatium asset** only after it passes the gate: a committed headless script
(`tools/blender/gate.py`, run via `blender --background --python`) plus a validator that fails loudly. Not an
interactive cleanup session. **The script is to be written for the first pilot part**, porting what is generic
from Riser's `tools/blender/gate.py`/`validate.py`.

### 4.1 Units, axes, transforms — **binding**

- 1 Blender unit = 1 metre = 1 Unity unit, **true scale**. Transforms applied. FBX export with Apply Transform,
  forward −Z, up Y, triangulated. Verify the axis mapping on the first Unity import (Riser measured
  `bakeAxisConversion = false`).
- **A vehicle part's long axis is +Y** (the stack/thrust axis); "forward" for capsules and cockpits is +Z.

### 4.2 Pivot and attach nodes — **binding**

- Stack parts: pivot at the **centre of the bottom attach plane**. Radial parts: pivot at the **surface contact point**.
- Attach nodes are empties named `node_<kind>_<name>` (`node_stack_top`, `node_stack_bottom`, `node_radial`,
  `node_dock`), +Y pointing out of the part. Stack-node diameters come from the **standard size table** kept in
  the style bible; the validator rejects off-standard diameters.
- Functional markers: `fx_thrust_<n>` (nozzle exit, −Y along exhaust), `fx_rcs_<n>`, `com_hint` (dry centre of mass).

### 4.3 Triangle budgets — starting values (desktop)

| Category | LOD0 | LOD1 | LOD2 | LOD3 |
|----------|------|------|------|------|
| Capsule / cockpit (hero) | 60,000 | 20,000 | 6,000 | 1,000 |
| Engine | 40,000 | 14,000 | 4,000 | 800 |
| Tank / structure / adapter | 8,000 | 3,000 | 800 | 200 |
| Small part (RCS, antenna, light) | 4,000 | 1,200 | 300 | — |
| Landing gear / mechanism | 20,000 | 7,000 | 2,000 | 400 |
| Facility piece | 80,000 | 25,000 | 6,000 | 1,000 |
| Surface prop | 6,000 | 2,000 | 500 | — |

The whole-vehicle and whole-scene budgets (tris, draw calls, VRAM) are set and measured **in a built player** on
the reference machines once the first scene exists. LOD naming is binding: `<asset-id>_LOD0/1/2/3`.

### 4.4 Materials — **binding in principle, details open**

- **HDRP Lit, metallic workflow**, PBR maps packed to HDRP's **mask map** (metallic, AO, detail mask, smoothness).
- **A shared material library** (aluminium, steel, titanium, composite, thermal blanket, paint, glass, rubber,
  ablator) over per-asset materials; parts differ by masks, decals and detail maps, so batching works and the
  look stays consistent.
- Generated Meshy base colour is source, not final: **no baked lighting or shadows** in albedo.
- Hard-surface shading: weighted normals, real bevels on silhouette edges, no faceting.
- Markings and wear are **decals / detail layers**, not baked into unique textures.
- Emissives (lights, hot nozzles) are separate channels driven from code through a view setter.

### 4.5 Collision — **binding**

- **No render-mesh colliders.** The gate emits `col_<name>` primitives or convex hulls (≤ 64 vertices each) —
  the fewest that cover the part.

### 4.6 Hygiene — **binding**

No loose geometry, no interior faces, no doubled geometry; UVs inside 0–1 (UV1 for lightmap/detail where used);
one object per logical moving part (gimbal, leg, hatch) with its pivot on the hinge.

### 4.7 Moving parts and characters

Mechanisms (gear, gimbals, hatches, solar arrays) are separate rigid objects with authored pivots, animated from
code or clips. Skinned characters — only if the design includes crew — follow Riser's crew gate pattern
(`gate_crew.py`).

---

## 5. Stage 4 — Unity

- Gate output lands in `Assets/_Project/Art/<category>/<asset-id>/`.
- Every art asset is **Addressable**, loaded through `IAssetService`, never `Resources` or a direct Addressables call.
- Import: Read/Write off, mesh compression off for hero parts / low for the rest, optimise mesh on, material
  import none, rig none unless skinned.
- Prefabs in `Assets/_Project/Prefabs/<Category>/`; gameplay references the **prefab** through a part
  definition (ScriptableObject), not the mesh. The definition, not the prefab, is the home of mass and dimensions.
- Textures: BC7 (albedo, mask), BC5 (normal); max size per category recorded here when measured. Virtual
  texturing / streaming decisions land with the planet rendering work.

### 5.1 Naming — **binding**

`<category>_<name>_<variant>`, lower snake case, stable from reference sheet to Addressable key, e.g.
`engine_vacuum_mid_a`, `tank_2m5_long_a`, `capsule_three_crew_a`. Addressable address: `<Category>/<asset-id>`
(e.g. `Parts/engine_vacuum_mid_a`).

---

## 6. Tooling setup

Registered at **local scope** for this project (in `~/.claude.json`, not committed), copied from Pond's working
entries: `unity` (AnkleBreaker bridge), `blender` (`uvx mcp-for-blender`), `meshy`
(`npx -y @meshy-ai/meshy-mcp-server`, key in the entry's `env`). Blender and Meshy **stay disabled outside art
sessions** (`/mcp`). Cloning Spatium on another machine brings none of it.

- **Blender MCP** — interactive exploration only; the gate is never run through it. Per session: in Blender enable
  the add-on and press **Start MCP Server**. Its Sketchfab/Poly Pizza/Hyper3D/Hunyuan3D tools are out of scope;
  Poly Haven is allowed.
- **Meshy MCP** — set or rotate the key only with `tools/art/set-meshy-key.sh`, run in your own terminal (hidden
  input, updates every project under `~/Unity`, verifies shape without printing the key). API access needs a
  Meshy Pro plan.
- **Traps carried from Riser:** GUI-launched clients do not read shell profiles, so `${VAR}` in MCP env does not
  resolve; servers are project-scoped, so `cd` to the repo before `claude mcp add`; **never echo a key** (including
  `${VAR:0:n}` expansions) into a transcript.

---

## 7. Provenance and licensing

Every shipped asset has a manifest entry: **source, prompt or generation parameters, licence, date**.

- **Generated (Astra → Meshy):** ours, subject to the Meshy plan question in §3.
- **Poly Haven:** CC0.
- **Public-domain agency data** (NASA imagery, elevation and albedo maps): record the dataset and URL; check each
  dataset's terms (some partner-agency data is not public domain).
- **Authored in Blender** by a committed script: ours; the recipe names the script and its checksum.
- **Everything else:** not permitted without a superseding ADR.
