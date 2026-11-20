# Review renders — batch 1 parts (T7), 2026-11-20

Rendered by `tools/blender/preview.py` from the **exported FBX + PNG textures** (what Unity receives), Cycles,
sun + physical sky (no HDRI), AgX. Each part has a three-quarter view `<id>.png` and a close-up
`<id>_detail.png`. The family renders assemble the vehicle through the attach nodes on the pad.

Look at these first:

1. `family_stack_on_pad.png` — the whole stack (about 54.6 m) on the mount, with the tower and apron.
2. `family_base_on_pad.png` — aft section: nine boosters in the mount, hold-down clamps, flame opening.
3. `engine_booster.png` and `engine_booster_detail.png` — the hero part.
4. `tank_3m7_l16.png` — the tank family surface (welded barrels, riveted skirts, joint rings, stencils).
5. `family_upper_stage.png` — interstage, upper tank, fairing at the swing arm.

The preview lighting is a neutral daylight test, not the game look. White paint and bare metal reflect a blue
sky, so the HDRP scene will read differently. Emission is off in these renders.

Regenerate: `tools/blender/build_parts.sh` (all parts) or `tools/blender/build_parts.sh <id>`.
