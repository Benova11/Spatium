#!/usr/bin/env bash
# Fetch NASA LRO LOLA gridded elevation (public domain, PDS Geosciences Node) and convert it to the project's height-grid
# format (tools/art/lola_convert.py; SHG1, read by Spatium.Core.Terrain.HeightGridDecoder). Idempotent and pinned: the two
# converted grids, the three labels and the global image carry SHA-256 pins below; outputs already present and matching
# mean nothing is fetched at all, and inputs already present and matching are not fetched again. Any mismatch fails the run.
# Raw downloads go to art-source/raw/nasa/lola/ (git-ignored); the converted grids are written to
# Assets/_Project/Art/Planets/Moon/ (Git LFS, *.bytes). Provenance: Assets/_Project/Art/Planets/PROVENANCE.md.
#
#   1. Global:   LDEM_16.IMG  — 16 px/deg (1.895 km at the equator), 5760 x 2880 int16, 33,177,600 bytes.
#   2. Regional: a 6 deg x 6 deg window of LDEM_256 (256 px/deg, 118 m) around the landing region in SW Mare
#                Tranquillitatis (3.70 N .. 2.30 S, 20.50 E .. 26.50 E; 1536 x 1536), cut out of the two 2.1 GB tiles
#                LDEM_256_00N_90N_000_180.IMG and LDEM_256_90S_00S_000_180.IMG by HTTP range requests (one 3,072-byte range
#                per row, ~4.7 MB in all) — the tiles themselves are never downloaded: every range request carries
#                max-filesize 3072 (a server ignoring Range would be cut off, not stream 2.1 GB), and each answer must be a
#                206 of exactly 3,072 bytes.
#   3. Band:     5.99 N .. 5.99 S, all longitudes — the reference lunar orbit's ground track — from SLDEM2015 (LOLA
#                co-registered with SELENE stereo: no streaks between LOLA's ground tracks, which LDEM_64 has at low
#                latitude), cut out of the 2.8 GB 128 px/deg float image by one 283,115,520-byte range request
#                (max-filesize the same; the answer must be a 206 of exactly that length), averaged 2 x 2 to 64 px/deg
#                (474 m) and columns rotated to start at 180 E.
#
# Requests carry a generic user agent and nothing else about the caller. curl's per-transfer options (fail, user agent,
# retry) reset at each "next" in a config file, so the window config repeats them in every entry; --fail-early stops the run
# at the first failed row.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RAW="$ROOT/art-source/raw/nasa/lola"
OUT="$ROOT/Assets/_Project/Art/Planets/Moon"
BASE=https://pds-geosciences.wustl.edu/lro/lro-l-lola-3-rdr-v1/lrolol_1xxx/data/lola_gdr/cylindrical/img
UA="Mozilla/5.0 (compatible; data-fetch)"

# Pins (SHA-256).
GLOBAL_OUT=moon_lola_ldem16.bytes
GLOBAL_OUT_SUM=f1ba49f54434fcbe017393950bca9f8a55f29e0fb41a90a4ad139ad3e1dd2b06
WINDOW_OUT=moon_lola_tranquillitatis_256.bytes
WINDOW_OUT_SUM=b488d2762ef6a15794666bfe4c425139eccc9849dc928755b7a91df89e107f84
LABEL_16_SUM=9aef29463ccc6ed3a3fbe0df3ecd830a99c69e16b564f455507dee2697096579
LABEL_256N_SUM=0d631ad27e215ebece591306e21f49d3c72e6b4da278c6cbaeb79199717dd54b
LABEL_256S_SUM=7b8bb0d163f33856fac49e8e77d85ea7917dc0acb1ec664c3d50447bfaf520f7
IMAGE_16_SUM=a511e40d7a3ea3275945b4da2a1df377133264fab0be94b7434b1cf8907254cb
BAND_OUT=moon_sldem2015_band64.bytes
BAND_OUT_SUM=657b965dcf09944f750afed7182310ee5b5daf9e8e97a7d44c41a77088a33190
LABEL_SLDEM_SUM=948d15d1a52db229521a6dfad64494c0f3dc437a55f048440f65f5d19b5a7493
BAND_PART_SUM=2fe72419b9325b18f80878b7b3c5518059991e39fffce3f8f80c0ed1f64a08f9
BAND_RANGE=1274019840-1557135359
BAND_BYTES=283115520
SLDEM=https://pds-geosciences.wustl.edu/lro/lro-l-lola-3-rdr-v1/lrolol_1xxx/data/sldem2015/global/float_img/sldem2015_128_60s_60n_000_360_float

sha() { shasum -a 256 "$1" | cut -d' ' -f1; }
matches() { [ -f "$1" ] && [ "$(sha "$1")" = "$2" ]; }
fail() { echo "fetch-lola: $*" >&2; exit 1; }

if matches "$OUT/$GLOBAL_OUT" "$GLOBAL_OUT_SUM" && matches "$OUT/$WINDOW_OUT" "$WINDOW_OUT_SUM" && matches "$OUT/$BAND_OUT" "$BAND_OUT_SUM"; then
  echo "fetch-lola: $GLOBAL_OUT, $WINDOW_OUT and $BAND_OUT present and matching their pins - nothing to fetch."
  exit 0
fi

mkdir -p "$RAW/rows" "$OUT"

# name, expected sha256: fetched only when missing or not matching; fails unless the download matches.
get() {
  local name="$1" sum="$2"
  matches "$RAW/$name" "$sum" && return
  curl -fsS -A "$UA" --retry 3 -o "$RAW/$name" "$BASE/$name"
  matches "$RAW/$name" "$sum" || fail "$name fails its checksum"
}

# Labels (the georeferencing the converter checks against).
get ldem_16.lbl "$LABEL_16_SUM"
get ldem_256_00n_90n_000_180.lbl "$LABEL_256N_SUM"
get ldem_256_90s_00s_000_180.lbl "$LABEL_256S_SUM"

# 1. Global grid.
if ! matches "$OUT/$GLOBAL_OUT" "$GLOBAL_OUT_SUM"; then
  get ldem_16.img "$IMAGE_16_SUM"
  python3 -I "$ROOT/tools/art/lola_convert.py" global "$RAW/ldem_16.lbl" "$RAW/ldem_16.img" "$OUT/$GLOBAL_OUT"
  matches "$OUT/$GLOBAL_OUT" "$GLOBAL_OUT_SUM" || fail "$GLOBAL_OUT does not match its pin"
fi

# 2. Regional window: rows by range request (one connection across the config's entries).
if ! matches "$OUT/$WINDOW_OUT" "$WINDOW_OUT_SUM"; then
  python3 -I "$ROOT/tools/art/lola_convert.py" window-config "$RAW/rows" "$BASE" "$UA" > "$RAW/window.curl"
  if [ -s "$RAW/window.curl" ]; then
    curl -sS --fail-early --config "$RAW/window.curl" > "$RAW/window.status"
    # One line per transfer: HTTP code, bytes, file. A range answer is a 206 of exactly one row.
    awk '$1 != 206 || $2 != 3072 { print; bad = 1 } END { exit bad }' "$RAW/window.status" \
      || fail "a row was not a 206 of 3,072 bytes (above); its file is not trusted"
  fi

  python3 -I "$ROOT/tools/art/lola_convert.py" window "$RAW/ldem_256_00n_90n_000_180.lbl" "$RAW/ldem_256_90s_00s_000_180.lbl" \
    "$RAW/rows" "$OUT/$WINDOW_OUT"
  matches "$OUT/$WINDOW_OUT" "$WINDOW_OUT_SUM" || fail "$WINDOW_OUT does not match its pin"
fi

# 3. Equatorial band: one range of the SLDEM2015 image.
if ! matches "$OUT/$BAND_OUT" "$BAND_OUT_SUM"; then
  if ! matches "$RAW/sldem2015_128.lbl" "$LABEL_SLDEM_SUM"; then
    curl -fsS -A "$UA" --retry 3 -o "$RAW/sldem2015_128.lbl" "$SLDEM.lbl"
    matches "$RAW/sldem2015_128.lbl" "$LABEL_SLDEM_SUM" || fail "sldem2015_128.lbl fails its checksum"
  fi

  if ! matches "$RAW/sldem2015_128_band.part" "$BAND_PART_SUM"; then
    status=$(curl -fsS -A "$UA" --retry 3 -r "$BAND_RANGE" --max-filesize "$BAND_BYTES" -o "$RAW/sldem2015_128_band.part" \
      -w "%{http_code} %{size_download}" "$SLDEM.img")
    [ "$status" = "206 $BAND_BYTES" ] || fail "the band was not a 206 of $BAND_BYTES bytes ($status)"
    matches "$RAW/sldem2015_128_band.part" "$BAND_PART_SUM" || fail "sldem2015_128_band.part fails its checksum"
  fi

  python3 -I "$ROOT/tools/art/lola_convert.py" sldem-band "$RAW/sldem2015_128.lbl" "$RAW/sldem2015_128_band.part" "$OUT/$BAND_OUT"
  matches "$OUT/$BAND_OUT" "$BAND_OUT_SUM" || fail "$BAND_OUT does not match its pin"
fi

echo "fetch-lola: wrote $OUT/$GLOBAL_OUT, $OUT/$WINDOW_OUT and $OUT/$BAND_OUT (pins match)"
