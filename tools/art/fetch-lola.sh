#!/usr/bin/env bash
# Fetch NASA LRO LOLA gridded elevation (public domain, PDS Geosciences Node) and convert it to the project's height-grid
# format (tools/art/lola_convert.py; SHG1, read by Spatium.Gameplay.Terrain.HeightGridDecoder). Idempotent: files already
# present with the pinned size/checksum are not fetched again. Raw downloads go to art-source/raw/nasa/lola/ (git-ignored);
# the converted grids are written to Assets/_Project/Art/Planets/Moon/ (Git LFS, *.bytes). Provenance:
# Assets/_Project/Art/Planets/PROVENANCE.md.
#
#   1. Global:   LDEM_16.IMG  — 16 px/deg (1.895 km at the equator), 5760 x 2880 int16, 33,177,600 bytes.
#   2. Regional: a 6 deg x 6 deg window of LDEM_256 (256 px/deg, 118 m) around the landing region in SW Mare
#                Tranquillitatis (3.70 N .. 2.30 S, 20.50 E .. 26.50 E; 1536 x 1536), cut out of the two 2.1 GB tiles
#                LDEM_256_00N_90N_000_180.IMG and LDEM_256_90S_00S_000_180.IMG by HTTP range requests (one 3,072-byte range
#                per row, ~4.7 MB in all) — the tiles themselves are never downloaded.
#
# Requests carry a generic user agent and nothing else about the caller.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RAW="$ROOT/art-source/raw/nasa/lola"
OUT="$ROOT/Assets/_Project/Art/Planets/Moon"
BASE=https://pds-geosciences.wustl.edu/lro/lro-l-lola-3-rdr-v1/lrolol_1xxx/data/lola_gdr/cylindrical/img
UA="Mozilla/5.0 (compatible; data-fetch)"
mkdir -p "$RAW/rows" "$OUT"

sha() { shasum -a 256 "$1" | cut -d' ' -f1; }

# file, expected size, expected sha256
get() {
  local name="$1" size="$2" sum="$3"
  if [ -f "$RAW/$name" ] && [ "$(wc -c < "$RAW/$name" | tr -d ' ')" = "$size" ] && [ "$(sha "$RAW/$name")" = "$sum" ]; then
    return
  fi
  curl -fsS -A "$UA" --retry 3 -o "$RAW/$name" "$BASE/$name"
  [ "$(wc -c < "$RAW/$name" | tr -d ' ')" = "$size" ] || { echo "fetch-lola: $name has the wrong size" >&2; exit 1; }
  [ "$(sha "$RAW/$name")" = "$sum" ] || { echo "fetch-lola: $name fails its checksum" >&2; exit 1; }
}

# Labels (the georeferencing the converter checks against).
for label in ldem_16.lbl ldem_256_00n_90n_000_180.lbl ldem_256_90s_00s_000_180.lbl; do
  [ -s "$RAW/$label" ] || curl -fsS -A "$UA" --retry 3 -o "$RAW/$label" "$BASE/$label"
done

# 1. Global grid.
get ldem_16.img 33177600 a511e40d7a3ea3275945b4da2a1df377133264fab0be94b7434b1cf8907254cb

# 2. Regional window: rows by range request (curl reuses one connection across --next).
python3 -I "$ROOT/tools/art/lola_convert.py" window-config "$RAW/rows" "$BASE" > "$RAW/window.curl"
if [ -s "$RAW/window.curl" ]; then
  curl -fsS -A "$UA" --retry 3 --config "$RAW/window.curl"
fi

python3 -I "$ROOT/tools/art/lola_convert.py" global "$RAW/ldem_16.lbl" "$RAW/ldem_16.img" "$OUT/moon_lola_ldem16.bytes"
python3 -I "$ROOT/tools/art/lola_convert.py" window "$RAW/ldem_256_00n_90n_000_180.lbl" "$RAW/ldem_256_90s_00s_000_180.lbl" \
  "$RAW/rows" "$OUT/moon_lola_tranquillitatis_256.bytes"
echo "fetch-lola: wrote $OUT/moon_lola_ldem16.bytes and $OUT/moon_lola_tranquillitatis_256.bytes"
shasum -a 256 "$OUT/moon_lola_ldem16.bytes" "$OUT/moon_lola_tranquillitatis_256.bytes"
