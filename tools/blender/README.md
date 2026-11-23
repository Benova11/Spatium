# tools/blender — procedural part generator and the art gate

Hard-surface parts are **authored by script** in headless Blender 5.2 LTS (not on PATH:
`/Applications/Blender.app/Contents/MacOS/Blender`). Python definitions are the source of truth: no `.blend`
files, no manual steps, fixed seeds. This replaces the "Meshy raw mesh → gate" route for revolved and
structural parts (spec §3 already required tanks, fairings and adapters to be procedural).

```sh
tools/blender/build_parts.sh                    # every part: generate, bake, export, validate, preview, + family render
tools/blender/build_parts.sh engine_booster     # selected parts only
NO_PREVIEW=1 tools/blender/build_parts.sh       # skip renders
```

A full run takes about 15 minutes on an M3 Max (Cycles bakes on the Metal GPU; CPU fallback works but is slower).
The first run after a Blender update spends about 2 minutes compiling Metal kernels.

## Pipeline per part (`build_part.py`)

1. **Generate** — `parts/<module>.py` builds a `Geo` per LOD from library primitives (`spatium_art/geom.py`):
   `lathe` (revolved profiles with real fillets; partial arcs with capped cut faces), chamfered `box` / `beam`,
   `prism` (extrusions and plates with holes), `tube` sweeps with bends. Every face carries UVs in
   *island-local metres* with analytic island bounds, a palette material, a surface tag and a slot.
2. **Pack UVs** — `uvpack.py` packs the LOD0 islands at one uniform texel density (shelf packer, 90° rotation,
   8–12 px padding, per-island density weights for hidden faces). LOD1/LOD2 are regenerated with fewer segments
   and reuse the LOD0 transforms, so all LODs share one texture set.
3. **Objects** — triangulated (shortest diagonal), sharp edges by angle (35°) + face-area weighted normals.
4. **Bake** (Cycles, LOD0 only) — position, normal, material/tag id, coverage and ambient occlusion per texel.
5. **Surface program** — the part's `surface(s)` writes base colour, roughness, metallic, height and emission
   as numpy functions of *part-space position* (`spatium_art/surface.py`, `parts/common.py`): welds, rivets,
   panel grooves, hatches, stencils (`font.py`, generic labels only), stripes, soot, heat tint, streaks.
   Features are seamless across islands and identical on every LOD. Height → tangent-space normal via
   texel-space gradients over the baked positions, dilated into the island margins.
6. **Write** — `<id>_BaseColor.png` (sRGB), `<id>_Normal.png` (OpenGL, +Y), `<id>_MaskMap.png` (HDRP: R metallic,
   G AO, B detail mask = 1, A smoothness), `<id>_Emissive.png` where declared; 8-bit PNG via `pngio.py`.
7. **Export** — one FBX with `<id>_LOD0/1/2` (moving parts are children `<name>_LOD<k>` with pivots on their
   hinges), node/marker empties, and `<id>.part.json` (dimensions, LOD tris, slots, textures, texel density,
   nodes, markers, mass estimate, COM hint, generator hashes).

Output: `Assets/_Project/Art/Parts/<id>/` (facilities: `Art/Facilities/<id>/`). No `.meta`, materials or prefabs:
the Unity import step creates them. Review renders: `art-source/review/parts/<date>/`.

## Conventions (binding; `spatium_art/standards.py` is the single home)

- Metres, true scale. Authoring frame: **Blender Z up = stack/thrust axis, +Y = crew / hatch / umbilical side**.
- FBX export: `axis_forward='-Z'`, `axis_up='Y'`, `apply_unit_scale=True`, `bake_space_transform=True`,
  triangulated, tangent space exported. Blender (x, y, z) → Unity (−x, z, −y): **long axis arrives as Unity +Y**;
  import with `bakeAxisConversion` off (Riser-measured).
- Pivot: stack parts at the centre of the bottom attach plane; engines at the centre of the top gimbal plane
  (they hang along −Z); facilities share the pad frame (origin on the apron at the pad centre). Radial parts
  (legs, wings, antenna, RCS quads): origin at the host contact point, the part extends along +X, +Z = host up,
  `node_attach` points back into the host (−X).
- Empties: `node_stack_top|bottom`, `node_radial_<n>`, `node_engine_<n>`, `node_vehicle`, `node_attach`; markers
  `fx_thrust_<n>` (nozzle exit centre), `fx_rcs_<n>`, `com_hint`. Each empty's local +Z (Blender) is its
  `direction` in the sidecar = local +Y in Unity. `fx_thrust`/`fx_rcs` also record `exhaust`.
- **Every node carries a `diameter`.** `node_stack_top` is the +Z-most stack node pointing +Z, `node_stack_bottom`
  the −Z-most pointing −Z (geometry may protrude beyond them: thrust cones, the heat-shield dish).
- Stack diameters from the standard table (1.25, 2.5, 3.7, 5.2, **9.0** m), **measured on the geometry** at the
  node plane.
- Budgets (LOD0/1/2): engine 40k/14k/4k; tank, structure, adapter 8k/3k/800; facility 80k/25k/6k; capsule (hero
  spacecraft) 60k/20k/6k; gear 20k/7k/2k; small 4k/1.2k/300.
- Moving parts are direct children of the LOD root in the FBX (Blender's Apply Transform does not convert
  grandchildren); the logical parent and the pivots, axes and stowed/deployed angles are in the sidecar's
  `objects[].logical_parent` and `mechanism`.
- ≤ 2 material slots (`<id>_main`, `<id>_hot` where code drives emission); one texture set per part, 2K for
  small/medium parts, 4K for large tanks, engines with large extensions, structures and facilities.

## Interiors (`stack_role="interior"`, e.g. `cockpit_2m5`)

An interior is built in its **host part's frame** (no attach nodes; the game parents it to the host's art at identity) into
`Art/Interiors/<id>/` (the content builder `CockpitContentBuilder` turns it into `Interiors/<id>`; the part importer ignores it).
Window openings are real holes on the host's windows (`spacecraft.CAPSULE_WINDOWS`, one home), panes in slot 1 (`glass`).
Extra markers: `eye_<who>` (direction = forward, `up`), `display_<name>` (RenderTexture quad: centre, direction = towards the eye,
`up`, `size` in metres), `light_<kind>_<n>` (direction = beam). Moving pieces are children; their axes and ranges are in the
sidecar's `mechanism` (right-handed, Blender part space), with the `host` part id. Review renders (`interior_preview.py`, from the
eye, with mock display pages and a windows-alignment check against the host's exterior) go to `art-source/review/parts/<date>-<id>/`.

## Validator (`validate.py`)

Re-imports the exported FBX (what Unity receives) and fails loudly on: sidecar completeness; texture presence,
format, size and the 60 MB LFS ceiling; LOD object naming and count; triangle budgets and LOD ordering;
material slot count/names; manifold / consistent winding / no loose or degenerate geometry; UVs inside 0–1;
UV overlap on LOD0 (1024 grid); bounding cylinder vs sidecar; FBX axis (raw import: long axis on file +Y);
node and marker names, positions and orientations (in file space); pivot rule; stack-node diameters.

## Adding a part

1. Pick or add a module in `parts/` (or add yours to `_MODULES` in `parts/__init__.py`). Shared numbers go in
   `parts/family.py`.
2. Write `build(lod) -> Geo` with library primitives. Use the same profile structure on every LOD (fewer
   segments, drop small pieces at LOD2); give every primitive a unique `key`. If resampling changes how a
   revolved profile groups into UV runs, pass `label=` to `lathe` (see the fairing).
3. Write `surface(s)`: select by tag/material/geometry (`s.t`, `s.m`, `s.N`, `s.r`, `s.z`), then use
   `restyle`, `s.groove`, `s.bead`, `s.dots`, `s.text`, `hatch`, `rivet_ring`, `soot`, `streaks`.
4. `register(PartSpec(...))` with category, budget class, texture size, tags, shell mass assumptions, preview
   camera hints.
5. `tools/blender/build_parts.sh <id>` and look at the renders before calling it done.

Other scripts: `preview.py` (renders from the exported FBX), `family_render.py` (the stacked vehicle on the
pad, assembled through the nodes), `palette_table.py` (prints `art-source/style/palette.md`'s table).
