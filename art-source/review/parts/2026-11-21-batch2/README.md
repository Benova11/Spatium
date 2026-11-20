# Review renders — art batch 2 (LV-9 and the lunar spacecraft)

Rendered by `tools/blender/preview.py` from the exported FBX + PNGs, with the same neutral sun and sky as batch 1.
`family_lander_landed.png` uses a black sky with a low sun. Each part has `<id>.png` (three-quarter) and
`<id>_detail.png` (close-up). Family renders assemble the vehicles through the attach nodes:

- `family_lv9_on_pad.png`: the whole ~170 m LV-9 stack on its pad. The eleven + three 9 m tank sections are
  twisted in 45-degree steps so the stack does not repeat.
- `family_lv9_base.png` and `family_lv9_top.png`: the aft section on the clamps, and the shroud / capsule at the
  crew access arm.
- `family_spacecraft.png`: descent stage on deployed legs, return stage with wings, HGA and RCS quads, heat
  shield and capsule (daylight, neutral ground).
- `family_lander_landed.png`: the same landed configuration under a low sun.

Regenerate: `tools/blender/build_parts.sh` (all parts and families) or `tools/blender/build_parts.sh <id>`.
