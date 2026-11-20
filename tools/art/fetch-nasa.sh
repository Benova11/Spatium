#!/usr/bin/env bash
# Re-fetch the NASA public-domain source imagery (not committed: art-source/raw/nasa/ is git-ignored).
# What ships is the processed copy under Assets/_Project/Art/{Planets,Sky}/ — see PROVENANCE.md there.
set -eu
D="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)/art-source/raw/nasa"; mkdir -p "$D"; cd "$D"
B=https://assets.science.nasa.gov/content/dam/science/esd/eo/images
get() { [ -s "$2" ] || curl -fSL -o "$2" "$1"; }
get "$B/bmng/bmng-topography-bathymetry/december/world.topo.bathy.200412.3x21600x10800.jpg" earth_day_21k.jpg   # Blue Marble Next Generation, Dec 2004
get "$B/imagerecords/144000/144898/BlackMarble_2016_3km.jpg" earth_night_13k.jpg                               # Black Marble 2016
get https://svs.gsfc.nasa.gov/vis/a000000/a004700/a004720/lroc_color_poles_8k.tif moon_color_8k.tif             # SVS CGI Moon Kit (LRO)
get https://svs.gsfc.nasa.gov/vis/a000000/a004700/a004720/ldem_16.tif moon_ldem_16.tif                          # LOLA elevation, 16 px/deg
get https://svs.gsfc.nasa.gov/vis/a000000/a004800/a004851/starmap_2020_4k.exr starmap_2020_4k.exr               # SVS Deep Star Maps 2020 (celestial coords)
