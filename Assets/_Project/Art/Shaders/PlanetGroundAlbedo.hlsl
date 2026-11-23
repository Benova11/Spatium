// Spatium — the sky planet's ground colour near the surface (Sprint 6 T2), one home for the two shaders that draw it: the sky planet
// (PlanetSky.shader, ShadeGround) and the launch site's ground patch (GroundSurface.hlsl), which turns into exactly this colour toward
// its rim so the two meet without a seam. The includer declares the uniforms below (the sky as material properties; the ground patch
// reads the same names as globals the sky adapter publishes) and samples the three detail texels itself (gradients are not allowed in
// the branches the sky runs this in).
//
// S6 T10: the land keeps the day map's own colour everywhere — brightened to a real land albedo (_LandGain: Blue Marble's land is a
// display image, about a third of the ground's reflectance, and under the air's in-scatter from 18 km it read as the same hazy blue as
// the sea) — and the tiled detail only modulates it. It used to be replaced within the site's coast range by the detail textures' own
// colours: a tiled 1 km grid across the land, and a continent that ended in blue where that range ended.
#ifndef SPATIUM_PLANET_GROUND_ALBEDO
#define SPATIUM_PLANET_GROUND_ALBEDO

#include "Assets/_Project/Art/Shaders/SurfaceWater.hlsl"

// The map's albedo near the ground: land brightened to its true reflectance and modulated by tiled detail (far, mid and, within ~900 m of
// the camera, near tiles) fading with distance; near the anchored site its own coast (SurfaceWater.hlsl) decides what is sea, with a band
// of sand on the land side and surf along it.
//   albedo        the map's albedo here, land already at its true reflectance (SpatiumLandAlbedo); water in: the map's water, out: after the site's coast
//   tGround       distance from the camera, m;      detailFade: the detail's weight (0..1)
//   siteMetres    metres east / north of the site;  coastRange: how far from the site its coast is drawn, m
float3 PlanetLocalGround(float3 albedo, inout float water, float tGround, float detailFade, float3 nearTexel, float3 farTexel, float3 midTexel,
    float2 siteMetres, float coastRange, float time)
{
    float mapWater = water;
    float nearWeight = saturate(1.0 - tGround / 900.0);
    // Modulation (keeps the map's colour): far and mid tiles, plus the near tile close up — gentler with distance, where a tile's
    // repeat would read as a grid.
    float3 detail = (farTexel / max(_DetailFarMean.rgb, 0.02)) * lerp(float3(1, 1, 1), midTexel / max(_DetailFarMean.rgb, 0.02), 0.6);
    detail = lerp(detail, detail * nearTexel / max(_DetailNearMean.rgb, 0.02), nearWeight);
    detail = lerp(float3(1, 1, 1), detail, 0.35 + 0.65 * nearWeight);

    // The site's coast: near the site (not near the camera: anywhere else on the body the map's coastline holds), at every height.
    float siteWeight = saturate(1.0 - length(siteMetres) / coastRange);
    water = SpatiumSurfaceWater(mapWater, siteMetres, coastRange, 0.0, 12.0);

    float3 land = albedo * lerp(float3(1, 1, 1), detail, detailFade);
    float surf = 0.0;
    [branch] if (siteWeight > 0.0)
    {
        float seaward = SpatiumSeaward(siteMetres);
        float sandBand = saturate(1.0 - abs(seaward + 90.0) / 150.0);
        surf = saturate(1.0 - abs(seaward - 14.0) / 22.0) * (0.55 + 0.45 * sin(siteMetres.y / 31.0 + seaward * 0.21 - time * 0.5)) * water;
        land = lerp(land, _ShoreSand.rgb * (0.75 + 0.5 * nearTexel.g), sandBand * siteWeight);
    }

    // The sea: the map's own water far from the site, the coastal sea colour near it.
    float3 sea = lerp(albedo, _SeaColor.rgb, siteWeight);
    float3 result = lerp(land, sea, water);
    return lerp(result, float3(0.82, 0.84, 0.84), siteWeight * surf * 0.85);
}

#endif
