#!/usr/bin/env bash
# Fetch the Earth's land/sea mask (M5 brief §G) and convert it to the project's SLM1 bitmask (tools/art/landsea_convert.py; read by
# Spatium.Core.Terrain.LandSeaMaskDecoder). Idempotent and pinned: the converted mask and the raw download carry SHA-256 pins; an
# output already present and matching means nothing is fetched, a raw file present and matching is not fetched again. Any mismatch
# fails the run. The raw download goes to art-source/raw/nasa/landsea/ (git-ignored); the mask is written to
# Assets/_Project/Art/Planets/Earth/ (Git LFS, *.bytes). Provenance: Assets/_Project/Art/Planets/PROVENANCE.md.
#
# Source: NASA GPM (Precipitation Measurement Missions) "IMERG Land-Sea Mask Binary", surfrac0.1.PPS.gz — percent water per
# 0.1 deg cell, 3600 x 1800 REAL*4, 4,842,227 bytes gzip'd (25,920,000 unpacked); a U.S. Government work. The brief's first choice,
# MODIS MOD44W (LP DAAC), needs an Earthdata login; this mask needs none and is already at the brief's 0.1 deg.
#
# The request carries a generic user agent and nothing else about the caller; it must answer 200 with exactly the pinned length.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RAW="$ROOT/art-source/raw/nasa/landsea"
OUT="$ROOT/Assets/_Project/Art/Planets/Earth"
URL=https://gpm.nasa.gov/sites/default/files/downloads/surfrac0.1.PPS.gz
UA="Mozilla/5.0 (compatible; data-fetch)"

RAW_NAME=surfrac0.1.PPS.gz
RAW_BYTES=4842227
RAW_SUM=fafedeebb975d3de8d9821b5229582e47d96904722c0979ce0143d8a559c0851
MASK=earth_landsea_01deg.bytes
MASK_SUM=7d1921fd0190e6ed98220de6b00d0d9ec157e59ab7b2ab384e2816426d9db08b

sha() { shasum -a 256 "$1" | cut -d' ' -f1; }
matches() { [ -f "$1" ] && [ "$(sha "$1")" = "$2" ]; }
fail() { echo "fetch-landsea: $*" >&2; exit 1; }

if matches "$OUT/$MASK" "$MASK_SUM"; then
  echo "fetch-landsea: $MASK present and matching its pin - nothing to fetch."
  exit 0
fi

mkdir -p "$RAW" "$OUT"
if ! matches "$RAW/$RAW_NAME" "$RAW_SUM"; then
  status=$(curl -fsS -A "$UA" --retry 3 --max-filesize "$RAW_BYTES" -o "$RAW/$RAW_NAME" -w "%{http_code} %{size_download}" "$URL")
  [ "$status" = "200 $RAW_BYTES" ] || fail "the mask was not a 200 of $RAW_BYTES bytes ($status)"
  matches "$RAW/$RAW_NAME" "$RAW_SUM" || fail "$RAW_NAME fails its checksum"
fi

python3 -I "$ROOT/tools/art/landsea_convert.py" "$RAW/$RAW_NAME" "$OUT/$MASK"
matches "$OUT/$MASK" "$MASK_SUM" || fail "$MASK does not match its pin"
echo "fetch-landsea: wrote $OUT/$MASK (pins match)"
