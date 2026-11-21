#!/usr/bin/env python3
"""Convert NASA LRO LOLA LDEM products (PDS3 simple-cylindrical int16 images) into Spatium's height-grid format.

Standard library only. Used by tools/art/fetch-lola.sh; see that script for the products.

SHG1 (little-endian): the magic b"SHG1", int32 columns, int32 rows, then float64s: first-sample latitude and longitude
(deg, the centre of row 0 / column 0), latitude step and longitude step (deg per sample; the latitude step is negative,
rows run north to south), scale (m per DN), offset (m), datum radius (m); then rows x columns int16 samples, row-major.
Height above the datum radius = offset + scale * DN. Read by Spatium.Core.Terrain.HeightGridDecoder.

PDS3 georeferencing (LOLA LDEM labels): the centre of 0-based line L is at latitude (LINE_PROJECTION_OFFSET - L) / res and
the centre of 0-based sample S at longitude CENTER_LONGITUDE + (S - SAMPLE_PROJECTION_OFFSET) / res, in degrees.
"""
import os
import re
import struct
import sys

MAGIC = b"SHG1"
HEADER = struct.Struct("<4sii7d")

# The regional window (fetch-lola.sh): 3.70 N .. 2.30 S, 20.50 E .. 26.50 E of LDEM_256, around 0.7 N, 23.5 E.
RES_256 = 256
TILE_SAMPLES_256 = 46080
NORTH_ROWS = range(22093, 23040)   # LDEM_256_00N_90N_000_180 lines: 3.6973 N .. 0.0020 N
SOUTH_ROWS = range(0, 589)         # LDEM_256_90S_00S_000_180 lines: 0.0020 S .. 2.2988 S
FIRST_SAMPLE = 5248                # 20.5020 E
WINDOW = 1536
NORTH_FILE = "ldem_256_00n_90n_000_180.img"

# The equatorial band (fetch-lola.sh), on LDEM_64's lattice (64 px/deg, 474 m; 5.992 N .. 5.992 S, all longitudes).
# Columns are rotated to start at 180 E, so the band's one blend seam (where a detail grid's weight falls to 0 at its first
# and last column) lies on the far side's 180th meridian.
RES_64 = 64

# The same band from SLDEM2015 (LOLA co-registered with SELENE Terrain Camera stereo: no gaps between LOLA's ground tracks,
# which leave interpolation streaks in LDEM_64 at low latitude): lines 6912 .. 8447 of the 128 px/deg float image
# (km above 1737.4 km), averaged 2 x 2 to 64 px/deg, so its samples sit exactly where LDEM_64's do.
RES_128 = 128
SLDEM_FIRST_LINE = 6912
SLDEM_LINES = 1536
SOUTH_FILE = "ldem_256_90s_00s_000_180.img"


def label(path):
    """The PDS3 keywords the conversion relies on, as floats."""
    text = open(path, "r", encoding="latin-1").read()
    keys = ["LINES", "LINE_SAMPLES", "SAMPLE_BITS", "SCALING_FACTOR", "OFFSET", "MAP_RESOLUTION",
            "LINE_PROJECTION_OFFSET", "SAMPLE_PROJECTION_OFFSET", "CENTER_LONGITUDE", "A_AXIS_RADIUS"]
    values = {}
    for key in keys:
        match = re.search(r"^\s*" + key + r"\s*=\s*([-+0-9.]+)", text, re.MULTILINE)
        if not match:
            raise SystemExit(f"lola_convert: {path} has no {key}")
        values[key] = float(match.group(1))
    if "LSB_INTEGER" not in text or values["SAMPLE_BITS"] != 16:
        raise SystemExit(f"lola_convert: {path} is not 16-bit little-endian")
    if values["OFFSET"] != 1737400.0 or values["A_AXIS_RADIUS"] != 1737.4:
        raise SystemExit(f"lola_convert: {path} is not on the 1737.4 km datum")
    return values


def write(out, columns, rows, first_lat, first_lon, lat_step, lon_step, scale, samples):
    tmp = out + ".tmp"
    with open(tmp, "wb") as f:
        f.write(HEADER.pack(MAGIC, columns, rows, first_lat, first_lon, lat_step, lon_step, scale, 0.0, 1737400.0))
        f.write(samples)
    os.replace(tmp, out)


def convert_global(lbl, img, out):
    lab = label(lbl)
    columns, rows, res = int(lab["LINE_SAMPLES"]), int(lab["LINES"]), lab["MAP_RESOLUTION"]
    data = open(img, "rb").read()
    if len(data) != columns * rows * 2:
        raise SystemExit(f"lola_convert: {img} is {len(data)} bytes, expected {columns * rows * 2}")
    first_lat = lab["LINE_PROJECTION_OFFSET"] / res
    first_lon = lab["CENTER_LONGITUDE"] - lab["SAMPLE_PROJECTION_OFFSET"] / res
    write(out, columns, rows, first_lat, first_lon, -1.0 / res, 1.0 / res, lab["SCALING_FACTOR"], data)


def row_path(rows_dir, name, line):
    return os.path.join(rows_dir, f"{name[:-4]}_{line:05d}.bin")


def window_config(rows_dir, base, user_agent):
    """A curl config fetching each window row not yet present (one range request per row, one connection).

    curl resets per-transfer options at each "next", so every entry carries its own: fail on HTTP errors, the generic user
    agent, retries, a 3,072-byte ceiling (a server that ignored Range would answer with the whole 2.1 GB tile: curl stops
    it at once) and a status line (HTTP code, bytes, file) the caller checks for a 206 of one row.
    """
    if '"' in user_agent or "\\" in user_agent:
        raise SystemExit("lola_convert: the user agent must not hold quotes or backslashes")
    entries = []
    for name, lines in ((NORTH_FILE, NORTH_ROWS), (SOUTH_FILE, SOUTH_ROWS)):
        for line in lines:
            path = row_path(rows_dir, name, line)
            if os.path.exists(path) and os.path.getsize(path) == WINDOW * 2:
                continue
            start = (line * TILE_SAMPLES_256 + FIRST_SAMPLE) * 2
            entries.append(
                f'url = "{base}/{name}"\n'
                f'range = "{start}-{start + WINDOW * 2 - 1}"\n'
                f'output = "{path}"\n'
                "fail\n"
                f'user-agent = "{user_agent}"\n'
                "retry = 3\n"
                f"max-filesize = {WINDOW * 2}\n"
                'write-out = "%{http_code} %{size_download} %{filename_effective}\\n"\n')
    sys.stdout.write("next\n".join(entries))


def convert_window(lbl_north, lbl_south, rows_dir, out):
    north, south = label(lbl_north), label(lbl_south)
    for lab in (north, south):
        if lab["MAP_RESOLUTION"] != RES_256 or lab["LINE_SAMPLES"] != TILE_SAMPLES_256:
            raise SystemExit("lola_convert: unexpected LDEM_256 tile layout")
    chunks = []
    for name, lines in ((NORTH_FILE, NORTH_ROWS), (SOUTH_FILE, SOUTH_ROWS)):
        for line in lines:
            path = row_path(rows_dir, name, line)
            data = open(path, "rb").read()
            if len(data) != WINDOW * 2:
                raise SystemExit(f"lola_convert: {path} is incomplete")
            chunks.append(data)
    if len(chunks) != WINDOW:
        raise SystemExit("lola_convert: the window is incomplete")
    first_lat = (north["LINE_PROJECTION_OFFSET"] - NORTH_ROWS.start) / RES_256
    first_lon = north["CENTER_LONGITUDE"] + (FIRST_SAMPLE - north["SAMPLE_PROJECTION_OFFSET"]) / RES_256
    # The south tile continues the north one row for row: its line 0 is one step south of the north tile's last line.
    south_first = south["LINE_PROJECTION_OFFSET"] / RES_256
    if abs(first_lat - len(NORTH_ROWS) / RES_256 - south_first) > 1e-9:
        raise SystemExit("lola_convert: the tiles do not join")
    write(out, WINDOW, WINDOW, first_lat, first_lon, -1.0 / RES_256, 1.0 / RES_256, north["SCALING_FACTOR"], b"".join(chunks))


def sldem_label(path):
    text = open(path, "r", encoding="latin-1").read()
    values = {}
    for key in ["LINES", "LINE_SAMPLES", "SAMPLE_BITS", "MAP_RESOLUTION", "LINE_PROJECTION_OFFSET", "SAMPLE_PROJECTION_OFFSET",
                "CENTER_LONGITUDE", "OFFSET"]:
        match = re.search(r"^\s*" + key + r"\s*=\s*([-+0-9.]+)", text, re.MULTILINE)
        if not match:
            raise SystemExit(f"lola_convert: {path} has no {key}")
        values[key] = float(match.group(1))
    if "PC_REAL" not in text or values["SAMPLE_BITS"] != 32 or "KILOMETER" not in text or values["OFFSET"] != 1737.4:
        raise SystemExit(f"lola_convert: {path} is not 32-bit little-endian km on the 1737.4 km datum")
    return values


def convert_sldem_band(lbl, part, out):
    from array import array
    lab = sldem_label(lbl)
    columns = int(lab["LINE_SAMPLES"])
    if lab["MAP_RESOLUTION"] != RES_128 or columns != 360 * RES_128:
        raise SystemExit("lola_convert: unexpected SLDEM2015 layout")
    heights = array("f")
    with open(part, "rb") as f:
        heights.frombytes(f.read())
    if sys.byteorder != "little":
        heights.byteswap()
    if len(heights) != SLDEM_LINES * columns:
        raise SystemExit(f"lola_convert: {part} holds {len(heights)} samples, expected {SLDEM_LINES * columns}")
    out_columns, out_rows, half = columns // 2, SLDEM_LINES // 2, columns // 4
    samples = array("h", bytes(2 * out_columns * out_rows))
    for row in range(out_rows):
        a = 2 * row * columns
        b = a + columns
        base = row * out_columns
        for c in range(out_columns):
            k = 2 * c
            km = 0.25 * (heights[a + k] + heights[a + k + 1] + heights[b + k] + heights[b + k + 1])
            # Rotated to start at 180 E, as the LDEM_64 band; 0.5 m per DN.
            samples[base + (c + half) % out_columns] = int(round(km * 2000.0))
    if sys.byteorder != "little":
        samples.byteswap()
    first_lat = (lab["LINE_PROJECTION_OFFSET"] - (SLDEM_FIRST_LINE + 0.5)) / RES_128
    first_lon = lab["CENTER_LONGITUDE"] + (2 * half + 0.5 - lab["SAMPLE_PROJECTION_OFFSET"]) / RES_128 - 360.0
    write(out, out_columns, out_rows, first_lat, first_lon, -1.0 / RES_64, 1.0 / RES_64, 0.5, samples.tobytes())


def main(argv):
    if len(argv) >= 2 and argv[1] == "global" and len(argv) == 5:
        convert_global(argv[2], argv[3], argv[4])
    elif len(argv) >= 2 and argv[1] == "window-config" and len(argv) == 5:
        window_config(argv[2], argv[3], argv[4])
    elif len(argv) >= 2 and argv[1] == "sldem-band" and len(argv) == 5:
        convert_sldem_band(argv[2], argv[3], argv[4])
    elif len(argv) >= 2 and argv[1] == "window" and len(argv) == 6:
        convert_window(argv[2], argv[3], argv[4], argv[5])
    else:
        raise SystemExit("usage: lola_convert.py global LBL IMG OUT | window-config ROWS BASE USER_AGENT | window LBL_N LBL_S ROWS OUT | sldem-band LBL PART OUT")


if __name__ == "__main__":
    main(sys.argv)
