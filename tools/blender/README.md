# tools/blender — the art gate

The headless Blender gate (ADR-0008, `docs/specs/2026-11-20-art-asset-pipeline.md` §4) lives here:
`gate.py` (stage LODs, attach nodes, collision proxies, FBX export), `validate.py` (mechanical checks), `test_gate.py`.

**Not written yet.** It is built with the first pilot part, porting what is generic from Riser's
`~/Unity/Riser/tools/blender/` (units/axes, pivots, budgets, LOD naming, `col_*` proxies, FBX round trip) and adding
Spatium's attach-node, standard-diameter and HDRP mask-map conventions. Run as:

Blender 5.2 LTS is installed at `/Applications/Blender.app` and is not on PATH.

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python-exit-code 1 --python tools/blender/gate.py -- \
  --recipe art-source/blend/<category>/<asset-id>/recipe.json \
  --output art-source/blend/<category>/<asset-id>/staged-v1
```

The gate never promotes output into `Assets/` by itself; a mechanical pass still needs a perceptual review.
