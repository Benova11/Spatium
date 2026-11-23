// Spatium — the launch site's coast (Sprint 6 T2), one home for the shaders that draw it: the sky planet's ground (PlanetSky.shader),
// the near ocean surface (OceanSurface.hlsl) and the site's ground patch (GroundSurface.hlsl). The planet map's half-kilometre water mask
// cannot draw a shoreline, so near the site the sea begins east of a gently wandering line (the launch-site definition's coast offset).
// The C# mirror for the ground patch's baked heights is LaunchSiteGroundBuilder.CoastLine (editor-only): keep the two in step.
//
// Globals, set every frame by the sky adapter (HdrpSkyRenderer.SetGroundDetail):
//   _SpatiumSiteEast.xyz / _SpatiumSiteNorth.xyz  the site's surface frame in the scene (unit vectors)
//   _SpatiumSiteOrigin.xy                         the scene origin's metres east / north of the site (unwrapped)
//   _SpatiumSiteOrigin.z                          where the coast runs, metres east of the site
//   _SpatiumSiteOrigin.w                          how far from the site the drawn coast reaches, metres (0: no anchored site)
#ifndef SPATIUM_SITE_COAST
#define SPATIUM_SITE_COAST

float4 _SpatiumSiteEast;
float4 _SpatiumSiteNorth;
float4 _SpatiumSiteOrigin;

// The coast's line, metres east of the site, at `north` metres north of it.
float SpatiumCoastLine(float north)
{
    return _SpatiumSiteOrigin.z + 260.0 * sin(north / 1700.0) + 120.0 * sin(north / 530.0 + 1.3) + 40.0 * sin(north / 170.0 + 0.7);
}

// Metres east / north of the site of a scene position (absolute scene space, not camera-relative).
float2 SpatiumSiteMetres(float3 positionScene)
{
    return _SpatiumSiteOrigin.xy + float2(dot(positionScene, _SpatiumSiteEast.xyz), dot(positionScene, _SpatiumSiteNorth.xyz));
}

// How much the site's own coast decides what is sea here: 1 at the site, fading to 0 at the coast's range (the map's coastline beyond).
float SpatiumCoastWeight(float2 siteMetres)
{
    return _SpatiumSiteOrigin.w > 0.0 ? saturate(1.0 - length(siteMetres) / _SpatiumSiteOrigin.w) : 0.0;
}

// Metres seaward of the coast line (negative inland).
float SpatiumSeaward(float2 siteMetres)
{
    return siteMetres.x - SpatiumCoastLine(siteMetres.y);
}

#endif
