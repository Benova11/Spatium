"""Print the material palette as the markdown table used in art-source/style/palette.md (plain python3 + numpy).

  cd tools/blender && python3 palette_table.py
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np  # noqa: E402
from spatium_art.surface import PALETTE, l2s  # noqa: E402

print("| Material | Kind | Linear base (R, G, B) | sRGB 8-bit | Roughness | Metallic |")
print("|---|---|---|---|---|---|")
for k, (c, r, m, kind) in PALETTE.items():
    s = [int(round(float(x) * 255)) for x in l2s(np.array(c))]
    print(f"| `{k}` | {kind} | {c[0]:.3f}, {c[1]:.3f}, {c[2]:.3f} | {s[0]}, {s[1]}, {s[2]} | {r:.2f} | {m:.2f} |")
