# Spatium style bible — core

Binding for every hard-surface asset. Derived from the approved mood board (`art-source/reference/mood/`,
2026-11-20: launch at dusk, lander on the Moon, orbit limb, capsule instruments).

## The look in words

- **Engineering-true, near-future, real-world hardware.** Things look built to fly by an agency or a serious
  contractor this decade: welded and riveted metal, composite, insulation blankets, bolted flanges, plumbing that
  goes somewhere. No sci-fi greebles, no glowing panels, no invented physics.
- **Grounded photorealism.** Physically plausible materials (palette.md values), one sun, real exposure. Albedo
  is unlit; nothing is painted into the base colour that the renderer should do (no baked light or shadow).
- **Restrained wear, physically motivated.** Launch vehicles are clean, but not new-in-box: faint run-off streaks,
  slightly different paint batches panel to panel, soot only where a plume or recirculation puts it (engine
  bells, aft heat shield, aft band, flame trench), heat tint only on hot metal (throat, turbine, nozzle
  extension), frost hints only where cryogens sit (LOX section: a cooler white and condensation streaks).
  Pads are used and weathered: scorch around the opening, rust bleed at joints, stained concrete.
- **Scale reads through detail size.** Detail is sized as on real hardware: weld beads 12–16 mm, rivets 10–15 mm,
  bolts at 45–60 mm pitch, panel joints 4–6 mm, stencils 35 mm (service labels) to 0.45 m (propellant names).
  Detail lives in the normal / roughness / base colour bakes, not in triangles; relief is exaggerated about
  2.5x so sub-texel features still read in HDRP.
- **Silhouettes earn their triangles.** Real bevels on every silhouette edge (fillets in revolved profiles,
  chamfered boxes), weighted normals, raised joint rings and flanges where hardware has them.
- **Colour is quiet.** White thermal paint and black composite dominate; bare metals are greys with a hue only
  where the alloy has one (copper chamber, gold MLI, heat tint). Accents are functional only: safety yellow and
  black hazard hatching, black stencils, red/white aviation bands on masts.

## Markings — allowed and never

- Allowed: generic service labels (LOX, CH4, GN2 PURGE, VENT, ACCESS 2B, T-0, NO STEP), quadrant numerals
  I–IV with alignment triangles, roll-pattern quadrants, hazard hatching, level numbers, part tags (TP-2, MOV).
- Never: logos, brands, agency insignia, flags, real vehicle names, real manufacturer replicas, mission patches,
  readable fictional company names.

## Standard sizes and frames (enforced by `tools/blender/validate.py`)

| Stack diameter | Radius | Use |
|---|---|---|
| 1.25 m | 0.625 m | small upper stages, probes |
| 2.5 m | 1.25 m | payload interfaces, small stages |
| **3.7 m** | **1.85 m** | **batch 1 launch vehicle family** |
| 5.2 m | 2.6 m | heavy stages, large fairings |
| **9.0 m** | **4.5 m** | **LV-9 super-heavy family (batch 2, spec 2026-11-21 §2.4, ADR-0023)** |

The table's single home is `tools/blender/spatium_art/standards.py` (`STACK_DIAMETERS`); every `node_stack_*` is
measured on the geometry against it (±2 mm). Authoring frame: Blender Z up = stack/thrust axis, +Y = crew /
hatch / umbilical side; FBX arrives in Unity with the long axis on +Y (Blender (x, y, z) → Unity (−x, z, −y)).

## Materials

Two slots at most per part (`<id>_main`, plus `<id>_hot` where code drives emission). One baked texture set per
part: BaseColor (sRGB), Normal (OpenGL / +Y), HDRP MaskMap (R metallic, G AO, B detail mask = 1, A smoothness),
Emissive where a part glows. Values come from `palette.md`.
