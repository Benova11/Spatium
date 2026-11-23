// Spatium — the sky planet's ground colour near the surface (Sprint 6 T2), one home for the two shaders that draw it: the sky planet
// (PlanetSky.shader, ShadeGround) and the launch site's ground patch (GroundSurface.hlsl), which turns into exactly this colour toward
// its rim so the two meet without a seam. The includer declares the uniforms below (the sky as material properties; the ground patch
// reads the same names as globals the sky adapter publishes) and samples the three detail texels itself (gradients are not allowed in
// the branches the sky runs this in).
#ifndef SPATIUM_PLANET_GROUND_ALBEDO
#define SPATIUM_PLANET_GROUND_ALBEDO

#include "Assets/_Project/Art/Shaders/SiteCoast.hlsl"

// The map's albedo near the ground: modulated by tiled detail (far, mid and, within ~900 m of the camera, near tiles), easing within a
// few tens of kilometres into the detail textures' own colours (the map is too dark and too coarse to stand on); near the anchored
// site its own coast (SiteCoast.hlsl) decides what is sea, with a band of sand on the land side and surf along it.
//   albedo        the map's albedo here;            water   in: the map's water heuristic, out: after the site's coast
//   tGround       distance from the camera, m;      detailFade, localWeight: the detail and local-colour weights (0..1)
//   siteMetres    metres east / north of the site;  coastRange: how far from the site its coast is drawn, m
float3 PlanetLocalGround(float3 albedo, inout float water, float tGround, float detailFade, float localWeight, float3 nearTexel, float3 farTexel,
    float3 midTexel, float2 siteMetres, float coastRange, float time)
{
    float nearWeight = saturate(1.0 - tGround / 900.0);
    // Modulation (keeps the map's colour): far and mid tiles, plus the near tile close up.
    float3 detail = (farTexel / max(_DetailFarMean.rgb, 0.02)) * lerp(float3(1, 1, 1), midTexel / max(_DetailFarMean.rgb, 0.02), 0.6);
    detail = lerp(detail, detail * nearTexel / max(_DetailNearMean.rgb, 0.02), nearWeight);
    // Local ground colour: within a few tens of kilometres the ground takes the detail textures' own
    // colours (the map is too dark and too coarse to stand on), easing back to the map with distance.
    float3 localGround = lerp(farTexel * (0.6 + 0.8 * midTexel), nearTexel * 1.15, nearWeight * 0.55) * _DetailGroundTint.rgb;
    float groundWeight = localWeight * localWeight;

    // The site's coast: near the site (not near the camera: anywhere else on the body the map's coastline holds).
    // The site's coast and its land colour hold at every height over the site (they must meet the site's ground patch at its rim
    // whether the camera is on the pad or 20 km up); elsewhere the local colour follows the camera's distance as before.
    float siteWeight = saturate(1.0 - length(siteMetres) / coastRange);
    float coastWeight = siteWeight;
    groundWeight = max(groundWeight, smoothstep(0.0, 0.35, siteWeight));
    float surfLevel = 0.0;
    [branch] if (coastWeight > 0.0)
    {
        float seaward = siteMetres.x - SpatiumCoastLine(siteMetres.y);
        float localSea = smoothstep(-12.0, 12.0, seaward);
        float sandBand = saturate(1.0 - abs(seaward + 90.0) / 150.0);
        float surf = saturate(1.0 - abs(seaward - 14.0) / 22.0) * (0.55 + 0.45 * sin(siteMetres.y / 31.0 + seaward * 0.21 - time * 0.5));
        localGround = lerp(localGround, _ShoreSand.rgb * (0.75 + 0.5 * nearTexel.g), sandBand * siteWeight);
        // Near the site the local coast decides what is sea; far away the map does.
        water = lerp(water, localSea, coastWeight);
        surfLevel = surf * localSea;
    }

    albedo *= lerp(float3(1, 1, 1), detail, detailFade * (1.0 - water));
    albedo = lerp(albedo, localGround, groundWeight * (1.0 - water));
    albedo = lerp(albedo, _SeaColor.rgb, groundWeight * water);
    albedo = lerp(albedo, float3(0.82, 0.84, 0.84), coastWeight * surfLevel * 0.85);
    return albedo;
}

#endif
