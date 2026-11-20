# art-source — working art, outside Assets/

Unity never imports this folder. Only Blender-gate output crosses into `Assets/` (ADR-0008).

| Folder | Holds |
|---|---|
| `style/` | The style bible: `README.md`, `palette.md/png`, `prompt-kit.md`, `scale-anchor/` (binding once written) |
| `reference/` | Astra reference sheets per `<category>/<asset-id>/`, prompts verbatim; `mood/` for mood boards |
| `raw/` | Meshy raw output + generation parameters, so the gate re-runs without paying again |
| `blend/` | Authored `.blend` sources and gate recipes/staging per asset |
| `review/` | Reviewed renders and handover READMEs, `<topic>/<date>/` |
| `audio/` | Audio sources before the audio gate |

Spec: `docs/specs/2026-11-20-art-asset-pipeline.md`.
