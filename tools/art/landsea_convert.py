"""Convert the NASA GPM IMERG land/sea mask (surfrac0.1.PPS: percent water per 0.1 deg cell) to the project's SLM1 bitmask.

Input: the gzip'd Fortran binary, IEEE REAL*4, 3600 x 1800 values = 25,920,000 bytes. The GPM page describes it as big-endian
(3600, 1800) from 90 N, 0 E; the file as served reads otherwise, checked against known land and sea (Sahara, Antarctica, Australia,
the Pacific, the North Atlantic, the Mediterranean: 15 of 15): it is little-endian, LATITUDE varies fastest, latitude from 89.95 S
northward, longitude columns from 179.95 W eastward (value index = column * 1800 + row_from_south). The byte order is chosen as the
one whose values are percentages (0..105; the file peaks at 104.2) and the converter checks those known points before writing.
Values: percent of the cell that is water. Rule: a cell is water when at least 50 % of it is water (the input is already 0.1 deg:
no resampling). The output rows run north to south.

Output (read by Spatium.Core.Terrain.LandSeaMaskDecoder), little-endian: b"SLM1", int32 columns, int32 rows, float64 first
cell-centre latitude and longitude (deg), latitude and longitude steps (deg); then rows x ceil(columns/8) bytes, row-major,
least significant bit first, 1 = water.

Usage: python3 -I landsea_convert.py <surfrac0.1.PPS.gz> <out.bytes>
Standard library only; the input is treated as untrusted data (sizes checked, nothing executed).
"""
import array
import gzip
import struct
import sys

COLUMNS, ROWS = 3600, 1800
WATER_THRESHOLD = 50.0


def main(source, target):
    with gzip.open(source, "rb") as f:
        raw = f.read(COLUMNS * ROWS * 4 + 1)
    if len(raw) != COLUMNS * ROWS * 4:
        raise SystemExit(f"landsea_convert: expected {COLUMNS * ROWS * 4} bytes, got {len(raw)}")
    values = None
    for order in ("little", "big"):
        candidate = array.array("f")
        candidate.frombytes(raw)
        if order != sys.byteorder:
            candidate.byteswap()
        if min(candidate) >= 0.0 and max(candidate) <= 105.0:
            values = candidate
            break
    if values is None:
        raise SystemExit("landsea_convert: neither byte order reads as percentages 0..105")

    def percent(latitude, longitude):
        """Percent water at a place (cell centres: latitude -89.95 + 0.1 i, longitude -179.95 + 0.1 j)."""
        i = min(ROWS - 1, max(0, round((latitude + 89.95) / 0.1)))
        j = round(((longitude + 179.95) % 360.0) / 0.1) % COLUMNS
        return values[j * ROWS + i]

    known = [(0, -160, True), (30, -140, True), (40, -40, True), (35, 18, True), (-20, 80, True), (25, -90, True),
             (23, 12, False), (-80, 0, False), (-25, 134, False), (72, -40, False), (48.85, 2.35, False), (60, 100, False)]
    for latitude, longitude, sea in known:
        if (percent(latitude, longitude) >= WATER_THRESHOLD) != sea:
            raise SystemExit(f"landsea_convert: layout check failed at {latitude}, {longitude}")

    row_bytes = (COLUMNS + 7) // 8
    bits = bytearray(row_bytes * ROWS)
    water = 0
    for r in range(ROWS):
        latitude_index = ROWS - 1 - r  # output row 0 is the northernmost
        for c in range(COLUMNS):
            if values[c * ROWS + latitude_index] >= WATER_THRESHOLD:
                bits[r * row_bytes + (c >> 3)] |= 1 << (c & 7)
                water += 1

    header = b"SLM1" + struct.pack("<ii", COLUMNS, ROWS) + struct.pack("<dddd", 89.95, -179.95, -0.1, 0.1)
    with open(target, "wb") as f:
        f.write(header)
        f.write(bits)
    print(f"landsea_convert: {COLUMNS} x {ROWS}, water fraction {water / (COLUMNS * ROWS):.4f}, wrote {target}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
