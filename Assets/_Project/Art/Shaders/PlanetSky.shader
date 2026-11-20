// Spatium planet sky — a fork of HDRP's PbrSky shader (Hidden/HDRP/Sky/PbrSky, HDRP 17.6) used through
// PhysicallyBasedSky.renderingMode = Material (ADR-0021). The atmosphere is HDRP's; the ground is ours:
// equirectangular day/night maps, a cloud layer with shadows, ocean glint, and the star field.
// Keep the structure in step with the HDRP original when upgrading the package.
Shader "Spatium/Sky/PlanetSky"
{
    Properties
    {
        [NoScaleOffset] _SurfaceDay("Surface (day, equirect)", 2D) = "gray" {}
        [NoScaleOffset] _SurfaceNight("Surface emission (night, equirect)", 2D) = "black" {}
        [NoScaleOffset] _CloudMap("Cloud cover (equirect, R)", 2D) = "black" {}
        [NoScaleOffset] _StarMap("Stars (cube)", Cube) = "black" {}
        _SurfaceTint("Surface tint", Color) = (1, 1, 1, 1)
        _NightIntensity("Night emission (nits)", Float) = 2.0
        _CloudOpacity("Cloud opacity", Range(0, 1)) = 1.0
        _CloudAlbedo("Cloud albedo", Range(0, 1)) = 0.85
        _CloudShadow("Cloud shadow strength", Range(0, 1)) = 0.6
        _CloudLongitudeOffset("Cloud longitude offset (turns)", Float) = 0
        _OceanGloss("Ocean glint strength", Range(0, 4)) = 1.0
        _OceanRoughness("Ocean roughness", Range(0.02, 0.5)) = 0.12
        _StarIntensity("Star intensity (nits)", Float) = 0.02
        [NoScaleOffset] _DetailNear("Ground detail, near (tiles 16 m)", 2D) = "gray" {}
        [NoScaleOffset] _DetailFar("Ground detail, far (tiles 1024 m)", 2D) = "gray" {}
        _DetailNearMean("Near detail mean colour", Color) = (0.5, 0.5, 0.5, 1)
        _DetailFarMean("Far detail mean colour", Color) = (0.5, 0.5, 0.5, 1)
        _DetailRange("Ground detail range (m)", Float) = 90000
        _DetailLocalRange("Local ground colour range (m)", Float) = 60000
        _DetailGroundTint("Local ground tint", Color) = (0.86, 0.98, 0.72, 1)
        _ShoreSand("Shore sand colour", Color) = (0.74, 0.68, 0.55, 1)
        _SeaColor("Coastal sea colour", Color) = (0.035, 0.11, 0.16, 1)
        _HasClouds("Has clouds", Float) = 1
        _HasOcean("Has ocean", Float) = 1
    }

    HLSLINCLUDE

    #pragma vertex Vert

    #pragma editor_sync_compilation
    #pragma target 4.5
    #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch switch2

    #pragma multi_compile_fragment _ LOCAL_SKY

    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/PhysicallyBasedSky/PhysicallyBasedSkyRendering.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/PhysicallyBasedSky/PhysicallyBasedSkyEvaluation.hlsl"

    // Set by the HDRP renderer (unused ones are kept so the property block binds cleanly).
    int _HasGroundAlbedoTexture;
    int _HasGroundEmissionTexture;
    int _HasSpaceEmissionTexture;
    float _GroundEmissionMultiplier;
    float _SpaceEmissionMultiplier;
    float4x4 _PlanetRotation;   // not set by HDRP for custom materials
    float4x4 _SpaceRotation;

    // Ours, set every frame by the sky service (HDRP does not pass rotations to a custom sky material).
    float4x4 _BodyFromScene;    // scene direction -> body-fixed direction (Y = north pole)
    float4x4 _StarsFromScene;   // scene direction -> star-map direction

    TEXTURE2D(_SurfaceDay);     SAMPLER(sampler_SurfaceDay);
    TEXTURE2D(_SurfaceNight);   SAMPLER(sampler_SurfaceNight);
    TEXTURE2D(_CloudMap);       SAMPLER(sampler_CloudMap);
    TEXTURECUBE(_StarMap);      SAMPLER(sampler_StarMap);

    TEXTURE2D(_DetailNear);     SAMPLER(sampler_DetailNear);
    TEXTURE2D(_DetailFar);      SAMPLER(sampler_DetailFar);
    float4 _DetailNearMean;
    float4 _DetailFarMean;
    float _DetailRange;
    float _DetailLocalRange;
    float4 _DetailGroundTint;
    float4 _ShoreSand;
    float4 _SeaColor;

    // Ground detail anchor, set every frame by the sky service: a surface frame fixed to the body (east and
    // north unit vectors in the scene), the scene origin's offset in that frame (metres, wrapped to the far
    // tile so it stays precise), and the strength (0 away from an anchored site).
    float3 _DetailEastScene;
    float3 _DetailNorthScene;
    float2 _DetailOriginOffset;
    float2 _DetailOriginAbsolute;   // the same offset, not wrapped: metres east/north of the anchored site
    float _DetailStrength;
    // The site's coast, from the launch-site definition (set with the anchor): where it runs, metres east of the site,
    // and how far from the site it is drawn before the map's own coastline takes over.
    float _CoastOffset;
    float _CoastRange;
    float _CloudLayerVisibility;    // 0 near the surface (volumetric clouds carry the view), 1 from high altitude

    float4 _SurfaceTint;
    float _NightIntensity;
    float _CloudOpacity;
    float _CloudAlbedo;
    float _CloudShadow;
    float _CloudLongitudeOffset;
    float _OceanGloss;
    float _OceanRoughness;
    float _StarIntensity;
    float _HasClouds;
    float _HasOcean;

    struct Attributes
    {
        uint vertexID : SV_VertexID;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
        output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID, UNITY_RAW_FAR_CLIP_VALUE);
        return output;
    }

    // Body-fixed direction (Y = north pole, +X through lat 0 / lon 0, east positive towards +Z) to equirect UV
    // (u = 0.5 at lon 0, v = 1 at the north pole), with derivatives that survive the ±180° seam.
    void EquirectUV(float3 d, out float2 uv, out float2 dx, out float2 dy)
    {
        float lon = atan2(d.z, d.x);
        float lat = asin(clamp(d.y, -1.0, 1.0));
        uv = float2(lon * (0.5 * INV_PI) + 0.5, lat * INV_PI + 0.5);
        float2 uvB = float2(frac(uv.x + 0.5) - 0.5, uv.y);  // same point, seam moved to lon 0
        float2 dxA = ddx(uv), dyA = ddy(uv), dxB = ddx(uvB), dyB = ddy(uvB);
        bool useB = (abs(dxB.x) + abs(dyB.x)) < (abs(dxA.x) + abs(dyA.x));
        dx = useB ? dxB : dxA;
        dy = useB ? dyB : dyA;
    }

    float2 EquirectUVPlain(float3 d)
    {
        return float2(atan2(d.z, d.x) * (0.5 * INV_PI) + 0.5, asin(clamp(d.y, -1.0, 1.0)) * INV_PI + 0.5);
    }

    float3 ShadeGround(float3 gN, float3 V, float tGround)
    {
        // All texture work happens before the light loop: gradients are not allowed inside it.
        float3 bodyN = mul((float3x3)_BodyFromScene, gN);
        float2 uv, dx, dy;
        EquirectUV(bodyN, uv, dx, dy);

        float3 albedo = SAMPLE_TEXTURE2D_GRAD(_SurfaceDay, sampler_SurfaceDay, uv, dx, dy).rgb * _SurfaceTint.rgb;
        float3 emission = SAMPLE_TEXTURE2D_GRAD(_SurfaceNight, sampler_SurfaceNight, uv, dx, dy).rgb;

        // Water: Blue Marble oceans are dark and blue-dominant. One heuristic, here only.
        float lum = dot(albedo, float3(0.3, 0.5, 0.2));
        float water = _HasOcean * saturate((albedo.b - max(albedo.r, albedo.g)) * 12.0 + 0.2) * saturate(1.0 - lum * 4.0);

        // Near the surface the map's half-kilometre texels are a blur: modulate it with tiled ground detail,
        // keeping the map's large-scale colour. Coordinates are built from the camera-relative hit point, so
        // they stay exact at planetary radii.
        float3 hitScene = _WorldSpaceCameraPos.xyz - V * tGround;
        float2 planeMetres = float2(dot(hitScene, _DetailEastScene), dot(hitScene, _DetailNorthScene));
        float2 localMetres = _DetailOriginOffset + planeMetres;
        float detailFade = _DetailStrength * saturate(1.0 - tGround / _DetailRange);
        float localWeight = _DetailStrength * saturate(1.0 - tGround / _DetailLocalRange);
        // Derivatives are taken here, outside the branches below: implicit-gradient samples are not allowed in dynamic
        // flow control, so the detail tiles are sampled with explicit gradients (one tile scale is a multiple of another).
        float2 localDx = ddx(localMetres), localDy = ddy(localMetres);

        // The close-up ground work runs only where it shows (within tens of kilometres of the camera, over an anchored
        // site's body); from orbit every ground pixel skips it.
        [branch] if (detailFade > 0.0 || localWeight > 0.0)
        {
            float3 nearTexel = SAMPLE_TEXTURE2D_GRAD(_DetailNear, sampler_DetailNear, localMetres / 16.0, localDx / 16.0, localDy / 16.0).rgb;
            float3 farTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, localMetres / 1024.0, localDx / 1024.0, localDy / 1024.0).rgb;
            float3 midTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, localMetres / 173.0 + 0.37, localDx / 173.0, localDy / 173.0).rgb;
            float nearWeight = saturate(1.0 - tGround / 900.0);
            // Modulation (keeps the map's colour): far and mid tiles, plus the near tile close up.
            float3 detail = (farTexel / max(_DetailFarMean.rgb, 0.02)) * lerp(float3(1, 1, 1), midTexel / max(_DetailFarMean.rgb, 0.02), 0.6);
            detail = lerp(detail, detail * nearTexel / max(_DetailNearMean.rgb, 0.02), nearWeight);
            // Local ground colour: within a few tens of kilometres the ground takes the detail textures' own
            // colours (the map is too dark and too coarse to stand on), easing back to the map with distance.
            float3 localGround = lerp(farTexel * (0.6 + 0.8 * midTexel), nearTexel * 1.15, nearWeight * 0.55) * _DetailGroundTint.rgb;
            float groundWeight = localWeight * localWeight;

            // The site's coast: the map's half-kilometre water mask cannot draw a shoreline, so near the site (not near
            // the camera: anywhere else on the body the map's coastline holds) the sea begins east of a gently wandering
            // line, with a band of sand on the land side and surf along it.
            float2 siteMetres = _DetailOriginAbsolute + planeMetres;
            float siteWeight = saturate(1.0 - length(siteMetres) / _CoastRange);
            float coastWeight = groundWeight * siteWeight;
            float surfLevel = 0.0;
            [branch] if (coastWeight > 0.0)
            {
                float coastLine = _CoastOffset + 260.0 * sin(siteMetres.y / 1700.0) + 120.0 * sin(siteMetres.y / 530.0 + 1.3) + 40.0 * sin(siteMetres.y / 170.0 + 0.7);
                float seaward = siteMetres.x - coastLine;
                float localSea = smoothstep(-12.0, 12.0, seaward);
                float sandBand = saturate(1.0 - abs(seaward + 90.0) / 150.0);
                float surf = saturate(1.0 - abs(seaward - 14.0) / 22.0) * (0.55 + 0.45 * sin(siteMetres.y / 31.0 + seaward * 0.21 - _Time.y * 0.5));
                localGround = lerp(localGround, _ShoreSand.rgb * (0.75 + 0.5 * nearTexel.g), sandBand * siteWeight);
                // Near the site the local coast decides what is sea; far away the map does.
                water = lerp(water, localSea, coastWeight);
                surfLevel = surf * localSea;
            }

            albedo *= lerp(float3(1, 1, 1), detail, detailFade * (1.0 - water));
            albedo = lerp(albedo, localGround, groundWeight * (1.0 - water));
            albedo = lerp(albedo, _SeaColor.rgb, groundWeight * water);
            albedo = lerp(albedo, float3(0.82, 0.84, 0.84), coastWeight * surfLevel * 0.85);
        }

        // The primary light (the sun) drives cloud shadows and the night side.
        float3 L0 = _CelestialLightCount > 0 ? -_CelestialBodyDatas[0].forward.xyz : float3(0, 1, 0);
        float NdotL0 = dot(gN, L0);

        float2 cloudOffset = float2(_CloudLongitudeOffset, 0);
        float cloud = _HasClouds * _CloudOpacity * _CloudLayerVisibility * SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, uv + cloudOffset, dx, dy).r;
        // Shadow: the cloud deck sits a few km up; look towards the sun along the surface.
        float3 Lbody = mul((float3x3)_BodyFromScene, L0);
        float3 tangentL = Lbody - bodyN * dot(Lbody, bodyN);
        float3 shadowN = normalize(bodyN + tangentL * (0.0012 / max(NdotL0, 0.15)));
        float cloudShadow = _HasClouds * _CloudOpacity * _CloudLayerVisibility * _CloudShadow
            * SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, EquirectUVPlain(shadowN) + cloudOffset, dx, dy).r;

        float a = _OceanRoughness * _OceanRoughness;
        float3 radiance = 0;

        for (uint i = 0; i < _CelestialLightCount; i++)
        {
            CelestialBodyData light = _CelestialBodyDatas[i];
            float3 L = -light.forward.xyz;
            float NdotL = dot(gN, L);

        #ifdef LOCAL_SKY
            float3 irradiance = light.color.rgb * SampleGroundIrradianceTexture(NdotL);
        #else
            float3 irradiance = light.color.rgb * saturate(NdotL);
        #endif

            float3 surface = INV_PI * albedo * irradiance * (1.0 - cloudShadow);

            // Sun glint on water (GGX lobe with Schlick Fresnel; the sea is rough at this scale).
            float3 H = normalize(L + V);
            float nh = saturate(dot(gN, H));
            float denom = nh * nh * (a * a - 1.0) + 1.0;
            float d = a * a / (PI * denom * denom);
            float f = 0.02 + 0.98 * pow(1.0 - saturate(dot(V, H)), 5.0);
            surface += water * _OceanGloss * d * f * 0.25 * irradiance * (1.0 - cloudShadow) * step(0.0, NdotL);

            radiance += lerp(surface, INV_PI * _CloudAlbedo * irradiance, cloud);
        }

        // Water also mirrors the sky: little straight down, nearly all of it towards the horizon (Fresnel). The sky's
        // radiance is approximated from the primary light's colour: deep blue overhead, pale near the horizon. Computed
        // once, outside the light loop, from light 0 (hidden under cloud like the rest of the surface).
        float3 light0Color = _CelestialLightCount > 0 ? _CelestialBodyDatas[0].color.rgb : float3(0, 0, 0);
        float ndv = saturate(dot(gN, V));
        float skyFresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
        float3 skyTint = lerp(float3(0.010, 0.024, 0.055), float3(0.034, 0.044, 0.056), pow(1.0 - ndv, 3.0));
        radiance += (1.0 - cloud) * water * skyFresnel * skyTint * light0Color * saturate(NdotL0 * 3.0 + 0.2);

        // City lights: only on the night side, hidden under cloud.
        float night = smoothstep(0.08, -0.12, NdotL0);
        radiance += emission * emission * (_NightIntensity * night * (1.0 - cloud));

        return radiance;
    }

    float4 RenderSky(Varyings input)
    {
        const float R = _PlanetaryRadius;
        const float3 V = GetSkyViewDirWS(input.positionCS.xy);
        const bool renderSunDisk = _RenderSunDisk != 0;
        float3 N; float r;

    #ifdef LOCAL_SKY
        const float3 O = _PBRSkyCameraPosPS;

        float tEntry = IntersectAtmosphere(O, V, N, r).x;
        float tExit  = IntersectAtmosphere(O, V, N, r).y;

        float cosChi = -dot(N, V);
        float cosHor = ComputeCosineOfHorizonAngle(r);
    #else
        N = float3(0, 1, 0);
        r = _PlanetaryRadius;
        float cosChi = -dot(N, V);
        float cosHor = 0.0f;
        const float3 O = N * r;

        float tEntry = 0.0f;
        float tExit  = IntersectSphere(_AtmosphericRadius, -dot(N, V), r).y;
    #endif

        bool rayIntersectsAtmosphere = (tEntry >= 0);
        bool lookAboveHorizon        = (cosChi >= cosHor);

        float  tFrag    = FLT_INF;
        float3 radiance = 0;

        if (renderSunDisk)
            radiance = RenderSunDisk(tFrag, tExit, V);

        if (rayIntersectsAtmosphere && !lookAboveHorizon)
        {
            float tGround = tEntry + IntersectSphere(R, cosChi, r).x;

            if (tGround < tFrag)
            {
                tFrag = -tGround;
                float3 gP = O + tGround * -V;
                float3 gN = normalize(gP);
                radiance = ShadeGround(gN, V, tGround);
            }
        }
        else if (tFrag == FLT_INF)
        {
            // V points towards the camera.
            float3 stars = SAMPLE_TEXTURECUBE_LOD(_StarMap, sampler_StarMap, mul((float3x3)_StarsFromScene, -V), 0).rgb;
            radiance += _StarIntensity * stars;
        }

        float3 skyColor = 0, skyOpacity = 0;

        #ifdef LOCAL_SKY
        if (rayIntersectsAtmosphere)
            EvaluatePbrAtmosphere(_PBRSkyCameraPosPS, V, tFrag, renderSunDisk, skyColor, skyOpacity);
        #else
        if (lookAboveHorizon)
            EvaluateDistantAtmosphere(-V, skyColor, skyOpacity);
        #endif

        skyColor += radiance * (1 - skyOpacity);
        skyColor *= _IntensityMultiplier;

        return float4(skyColor, 1.0);
    }

    float4 FragBaking(Varyings input) : SV_Target
    {
        return RenderSky(input);
    }

    float4 FragRender(Varyings input) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
        float4 value = RenderSky(input);
        value.rgb *= GetCurrentExposureMultiplier();
        return value;
    }

    ENDHLSL

    SubShader
    {
        Tags{ "RenderPipeline" = "HDRenderPipeline" }
        Pass
        {
            Name "PBRSky Cubemap"
            ZWrite Off ZTest Always Blend Off Cull Off
            HLSLPROGRAM
                #pragma fragment FragBaking
            ENDHLSL
        }

        Pass
        {
            Name "PBRSky"
            ZWrite Off ZTest LEqual Blend Off Cull Off
            HLSLPROGRAM
                #pragma fragment FragRender
            ENDHLSL
        }
    }
    Fallback Off
}
