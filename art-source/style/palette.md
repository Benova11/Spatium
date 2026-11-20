# Spatium material palette (PBR, HDRP Lit metallic workflow)

Single home of the numbers: `PALETTE` in `tools/blender/spatium_art/surface.py`. The table below is printed by
`cd tools/blender && python3 palette_table.py`; paste it here after changing a value. Base colour is linear
(what the shader multiplies); the sRGB column is what lands in `<id>_BaseColor.png` before per-texel variation.
For metals the base colour is the specular colour F0. Dielectric albedos stay between ~2 % (rubber, soot) and
~65 % linear (white thermal paint): nothing is pure black or pure white.

| Material | Kind | Linear base (R, G, B) | sRGB 8-bit | Roughness | Metallic |
|---|---|---|---|---|---|
| `paint_white` | paint | 0.638, 0.638, 0.604 | 209, 209, 204 | 0.38 | 0.00 |
| `paint_grey` | paint | 0.274, 0.285, 0.296 | 143, 145, 148 | 0.50 | 0.00 |
| `paint_dark` | paint | 0.059, 0.061, 0.064 | 69, 70, 71 | 0.55 | 0.00 |
| `paint_black` | paint | 0.033, 0.033, 0.035 | 51, 51, 52 | 0.50 | 0.00 |
| `paint_yellow` | paint | 0.674, 0.367, 0.010 | 214, 163, 26 | 0.55 | 0.00 |
| `paint_red` | paint | 0.263, 0.012, 0.007 | 140, 28, 20 | 0.55 | 0.00 |
| `stainless` | metal | 0.560, 0.560, 0.550 | 197, 197, 196 | 0.36 | 1.00 |
| `al_li` | metal | 0.800, 0.800, 0.790 | 231, 231, 230 | 0.38 | 1.00 |
| `composite_black` | composite | 0.036, 0.036, 0.040 | 54, 54, 56 | 0.42 | 0.00 |
| `copper_chamber` | metal | 0.620, 0.360, 0.260 | 206, 162, 139 | 0.40 | 1.00 |
| `niobium` | metal | 0.160, 0.155, 0.165 | 111, 110, 113 | 0.62 | 0.55 |
| `steel_nozzle` | metal | 0.360, 0.330, 0.310 | 162, 155, 151 | 0.48 | 1.00 |
| `inconel` | metal | 0.500, 0.480, 0.450 | 188, 184, 179 | 0.44 | 1.00 |
| `titanium` | metal | 0.500, 0.470, 0.430 | 188, 182, 175 | 0.40 | 1.00 |
| `ablative_tan` | fabric | 0.233, 0.155, 0.084 | 133, 110, 82 | 0.85 | 0.00 |
| `blanket_aft` | fabric | 0.507, 0.477, 0.406 | 189, 184, 171 | 0.88 | 0.00 |
| `mli_gold` | foil | 0.950, 0.700, 0.300 | 249, 218, 149 | 0.20 | 1.00 |
| `mli_silver` | foil | 0.860, 0.860, 0.860 | 239, 239, 239 | 0.16 | 1.00 |
| `concrete` | concrete | 0.296, 0.285, 0.253 | 148, 145, 138 | 0.92 | 0.00 |
| `galvanised` | galv | 0.600, 0.610, 0.620 | 203, 205, 206 | 0.48 | 0.90 |
| `steel_painted` | paint | 0.187, 0.196, 0.196 | 120, 122, 122 | 0.60 | 0.00 |
| `rubber_black` | paint | 0.020, 0.020, 0.020 | 38, 38, 38 | 0.85 | 0.00 |

## What each is for

- **White thermal paint** (`paint_white`): tank sections, aft skirt, fairing, raceways. Panel-to-panel batch
  variation about ±3 %, sheen variation about ±0.05 roughness; welds show through the paint as raised beads.
- **Bare stainless** (`stainless`): feed lines, hold-down fittings, actuator rods, clamp jaws, separation bands.
- **Aluminium-lithium** (`al_li`): tank domes, skirt interiors, flanges, separation ring, isogrid adapter.
- **Carbon composite black** (`composite_black`): interstage, COPV overwrap, fairing seam edges.
- **Engine alloys**: `copper_chamber` (copper-alloy injector face / chamber liner), `inconel` (jackets,
  manifolds, turbopump housings), `steel_nozzle` (regeneratively cooled tube-wall bell, heat-tinted straw to
  blue near the throat), `niobium` (C-103 nozzle extension with a matte charcoal silicide coating),
  `titanium` (gimbal, clevises).
- **Ablative / blanket tan** (`ablative_tan`, `blanket_aft`): engine boots, aft heat-shield quilting, fairing
  acoustic blankets.
- **Gold / silver MLI** (`mli_gold`, `mli_silver`): crinkled foil insulation (LOX lines now; landers later).
- **Pad**: `concrete`, `galvanised` (gratings, rails, deluge pipes, masts), `steel_painted` (structure),
  `paint_yellow` / `paint_black` hazard markings, `paint_red` aviation bands.

Soot (`tools/blender/parts/common.py: soot`) blends towards an albedo of ~2.5 % linear at roughness 0.9 and
removes metalness; it is only applied where a plume, recirculation or launch blast would put it.
