# ADR-0024: The Moon — terrain patches from the Core height field, a regolith shader, detail in the shader only

- **Status:** Accepted (producer, under the GM's standing approval of 2026-11-20; GM may overturn)
- **Date:** 2026-11-21
- **Related:** [ADR-0021](0021-planets-through-the-hdrp-sky.md) (refines its "local space" and "other bodies"), [ADR-0012](0012-floating-origin-and-layered-scale-spaces.md), [ADR-0020](0020-vehicle-contact-in-core.md), M4 brief §E

## Context

M4 lands on the Moon. ADR-0021 drew one planet through HDRP's sky with "terrain patches from `ITerrainModel`" promised for
local space and other bodies as HDRP celestial-light discs. The Moon must look right from the Earth down to a footpad, the
legs must meet the ground the contact model uses, and the LOLA data (1.9 km global, 118 m at the landing region) cannot
show what the eye sees below ~100 m.

## Decision

- **Body switch.** The sky's planet is the floating origin's body (the reference body: the hand-over is the
  sphere-of-influence change); its companion is its first moon, or for a moon its planet (`ISkyBodySelection`). An airless
  planet is the same sky with zero air. The companion is drawn **in the sky shader** with its own maps (ray-sphere, its
  day/cloud/relief maps, a thin air limb), not as an HDRP light disc; the companion light only lights objects, at
  geometric albedo × sunlight × (R/d)² × Lambert-sphere phase (earthshine on the Moon's night side).
- **Hand-over.** Below `TerrainSettings.ActivationAltitude` (400 km) a body with height data is drawn by **cube-sphere
  quadtree patches** (32 × 32 cells, skirts, built on background threads into pooled buffers, posed through the floating
  origin from body-fixed double centres). The sky's own sphere then drops under the body's lowest ground, so it never shows
  through and the camera is never inside it. The camera's far plane is 3,000 km so the patches reach the horizon from orbit.
- **One ground.** Every patch vertex is at R + h(φ, λ) of the same `BodyHeightField.Sample` the contact model reads; between
  vertices the flat triangles stay within |h″|L²/8 + L²/8R (under 1 cm at the deepest level, 5.2 m cells). Nothing displaces
  a vertex beyond the data.
- **Detail is visual only, in the shader.** The regolith shader (a generated fork of HDRP Lit whose surface function is ours,
  `tools/art/fork-regolith-shader.py`) draws seeded craters (2 km to 0.5 m), undulation and grain as normals and albedo, each
  octave only below the data's own resolution and above the pixel footprint, with the crater bowls' own shadows at a low Sun
  computed analytically. No visible height comes from it, so the pads stand on the drawn ground.
- **Photometry.** Lunar-Lambert with the opposition surge, shared by the sky shader and the regolith
  (`LunarPhotometry.hlsl`), so the far and near Moon agree.
- **Far relief.** The sky shader's Moon carries a relief normal map baked from LDEM_16 at import (`LunarSurfaceBuilder`).

## Alternatives considered

- **Procedural crater displacement shared with Core** — would make the pads meet bumps the eye sees, but changes the
  contact ground and Core (out of scope for M4). Deferred; the shader's crater function is written to move into Core.
- **HDRP Lit material with detail maps** — tiles visibly, cannot do the photometry or the crater shadows. Rejected.
- **Stacked scaled-space camera for the far Moon** — ADR-0021's reasons stand. Rejected.

## Consequences

- **Positive:** one ground for physics and picture; the Moon from LEO, the coast, orbit and the surface by one pipeline.
- **Negative:** the regolith shader is a fork of HDRP Lit (re-run the fork script after an HDRP upgrade); shader-only craters
  cast no shadow on the lander or across each other; a pop of relief at the limb when the patches take over at 400 km;
  outside the 118 m tile the ground is the 1.9 km grid with shader detail.
