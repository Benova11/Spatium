// Spatium — where the sea is (S6 T10): ONE coast for every shader that draws the Earth's ground or sea — the sky planet's ground
// (PlanetSky.shader), the near ocean surface (OceanSurface.hlsl) and the site's ground patch (GroundSurface.hlsl). Away from the anchored
// site the day map decides (Blue Marble water is dark and blue-dominant: the same heuristic everywhere, so the far ground, the near sea
// and the patch's rim agree to the texel and the coastline runs on unbroken as the view climbs); near the site its own hand-shaped coast
// (SiteCoast.hlsl) takes over, blended by distance from the site.
#ifndef SPATIUM_SURFACE_WATER
#define SPATIUM_SURFACE_WATER

#include "Assets/_Project/Art/Shaders/SiteCoast.hlsl"

// How much of a day-map texel is open water, 0..1 (its albedo after the planet's contrast and scale).
float SpatiumMapWater(float3 mapAlbedo)
{
    float lum = dot(mapAlbedo, float3(0.3, 0.5, 0.2));
    return saturate((mapAlbedo.b - max(mapAlbedo.r, mapAlbedo.g)) * 12.0 + 0.2) * saturate(1.0 - lum * 4.0);
}

// The map's albedo with its land brought to the ground's true reflectance (Blue Marble is a display image: its land is about a third as
// bright as the ground; its water is left as it is).
float3 SpatiumLandAlbedo(float3 mapAlbedo, float mapWater, float landGain)
{
    return mapAlbedo * lerp(landGain, 1.0, mapWater);
}

// The site's coast: 1 seaward of its line (a smooth step `width` metres wide, offset `shift` metres seaward), 0 inland.
float SpatiumSiteSea(float2 siteMetres, float shift, float width)
{
    return smoothstep(shift - width, shift + width, SpatiumSeaward(siteMetres));
}

// Water here: the map's, with the site's coast deciding near the site (weight 1 at the site, 0 at the coast's range).
float SpatiumSurfaceWater(float mapWater, float2 siteMetres, float coastRange, float shift, float width)
{
    float weight = coastRange > 0.0 ? saturate(1.0 - length(siteMetres) / coastRange) : 0.0;
    return lerp(mapWater, SpatiumSiteSea(siteMetres, shift, width), weight);
}

#endif
