# Provenance — planet and sky imagery

All NASA, public domain (no copyright; credit requested). Re-fetch: `tools/art/fetch-nasa.sh` (imagery),
`tools/art/fetch-lola.sh` (lunar elevation).

| File | Source | Credit |
|---|---|---|
| `Earth/earth_day.jpg` | Blue Marble Next Generation w/ topography and bathymetry, Dec 2004, 21600×10800 | NASA Earth Observatory (Reto Stöckli) |
| `Earth/earth_night.jpg` | Black Marble 2016, 3 km | NASA Earth Observatory / Suomi NPP VIIRS |
| `Moon/moon_color.jpg` | CGI Moon Kit colour map 8k (LRO WAC), converted TIFF → JPEG | NASA's Scientific Visualization Studio |
| `Moon/moon_lola_ldem16.bytes` | LRO LOLA gridded DEM `LDEM_16.IMG` (16 px/deg, 1.895 km at the equator, 5760 × 2880 int16, 0.5 m/DN on the 1,737.4 km datum), PDS Geosciences Node `lro-l-lola-3-rdr-v1/lrolol_1xxx/data/lola_gdr/cylindrical/img/`, fetched 2026-11-20 (sha256 `a511e40d…54cb`); repacked to SHG1 (header + the same samples) by `tools/art/fetch-lola.sh` | NASA/GSFC LOLA Science Team (Smith et al.) |
| `Moon/moon_lola_tranquillitatis_256.bytes` | LRO LOLA `LDEM_256_00N_90N_000_180.IMG` + `LDEM_256_90S_00S_000_180.IMG` (256 px/deg, 118 m), the 6° × 6° window 3.70° N–2.30° S, 20.50°–26.50° E (1536 × 1536) cut by HTTP range requests, same source and date; SHG1 | NASA/GSFC LOLA Science Team |
| `Moon/moon_relief_normal.png` | Derived, not fetched: a tangent-space relief normal map (east, north, up), 4096 × 2048, baked from `moon_lola_ldem16.bytes` by `EditorTools/Content/LunarSurfaceBuilder` (the bicubic field and analytic gradient the contact model uses); delete it to re-bake | NASA/GSFC LOLA Science Team (data) |
| `../Sky/starmap_4k.exr` | Deep Star Maps 2020, 4k, celestial coordinates | NASA/Goddard Space Flight Center Scientific Visualization Studio; Gaia DR2: ESA/Gaia/DPAC |
