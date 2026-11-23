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
        _LandGain("Land albedo gain (the map's land to the ground's reflectance)", Float) = 1
        _HasClouds("Has clouds", Float) = 1
        _HasOcean("Has ocean", Float) = 1
        [NoScaleOffset] _SurfaceNormal("Relief normals (equirect; east, north, up)", 2D) = "bump" {}
        _HasSurfaceNormal("Has relief normals", Float) = 0
        [NoScaleOffset] _SurfaceHeight("Relief heights (equirect, 16-bit)", 2D) = "black" {}
        _SurfaceHeightRange("Relief heights: floor, span, body radius (m)", Vector) = (0, 1, 1, 0)
        _HasSurfaceHeight("Has relief heights", Float) = 0
        _SurfaceContrast("Surface map contrast (power)", Float) = 1
        _SurfaceScale("Surface map scale (to normal albedo)", Float) = 1
        _LunarPhotometry("Lunar photometry (0 Lambert, 1 lunar-Lambert)", Range(0, 1)) = 0
        _Airless("Airless (direct sunlight only on the ground)", Float) = 0
        _SkyRadianceCalibration("Sky-pass radiance calibration (airless ground, companion)", Float) = 1
        _OppositionAmplitude("Opposition surge B0", Float) = 0.4
        _OppositionWidth("Opposition surge width h", Float) = 0.07

        // The companion body (set by the sky service from that body's own sky material).
        [NoScaleOffset] _CompanionDay("Companion surface (equirect)", 2D) = "gray" {}
        [NoScaleOffset] _CompanionNormal("Companion relief normals", 2D) = "bump" {}
        [NoScaleOffset] _CompanionClouds("Companion clouds", 2D) = "black" {}
        _CompanionTint("Companion surface tint", Color) = (1, 1, 1, 1)
        _CompanionContrast("Companion map contrast", Float) = 1
        _CompanionScale("Companion map scale", Float) = 1
        _HasCompanion("Has companion", Float) = 0
        _CompanionHasClouds("Companion has clouds", Float) = 0
        _CompanionHasNormal("Companion has relief normals", Float) = 0
        _CompanionAtmosphere("Companion air (0 airless, 1 Earth)", Float) = 0
        _CompanionLunar("Companion lunar photometry", Float) = 0
        _CompanionIrradiance("Companion light on the night side (lux)", Float) = 0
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
    float _LandGain;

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

    TEXTURE2D(_SurfaceNormal);  SAMPLER(sampler_SurfaceNormal);
    float _HasSurfaceNormal;
    TEXTURE2D(_SurfaceHeight);  SAMPLER(sampler_SurfaceHeight);
    float4 _SurfaceHeight_TexelSize;
    float4 _SurfaceHeightRange;
    float _HasSurfaceHeight;
    float _SurfaceContrast;
    float _SurfaceScale;
    float _LunarPhotometry;
    float _Airless;
    // HDRP multiplies the sky by its intensity (1/1.2 at "Exposure 0"); lit geometry is not. This undoes it where the sky must
    // match geometry: an airless planet's ground (the terrain patches take over from it) and the companion. The Earth's ground
    // keeps its tuned look.
    float _SkyRadianceCalibration;
    float _OppositionAmplitude;
    float _OppositionWidth;

    TEXTURE2D(_CompanionDay);     SAMPLER(sampler_CompanionDay);
    TEXTURE2D(_CompanionNormal);  SAMPLER(sampler_CompanionNormal);
    TEXTURE2D(_CompanionClouds);  SAMPLER(sampler_CompanionClouds);
    float4 _CompanionTint;
    float _CompanionContrast;
    float _CompanionScale;
    float _HasCompanion;
    float _CompanionHasClouds;
    float _CompanionHasNormal;
    float _CompanionAtmosphere;
    float _CompanionLunar;
    float _CompanionIrradiance;
    float4 _CompanionDirection;     // xyz: unit direction to its centre (scene); w: sin of its angular radius
    float4x4 _CompanionFromScene;   // scene direction -> the companion's body-fixed direction

    #include "Assets/_Project/Art/Shaders/LunarPhotometry.hlsl"
    #include "Assets/_Project/Art/Shaders/PlanetGroundAlbedo.hlsl"
    // The sea's waves (shared with the near ocean surface, Ocean.shader): globals set by the ocean adapter; strength 0 off the sea.
    #include "Assets/_Project/Art/Shaders/Ocean/OceanWaves.hlsl"

    // A relief normal (east, north, up in the texture) at body-fixed direction d (Y = north), as a body-fixed vector.
    float3 ReliefNormal(float3 d, float3 encoded)
    {
        float h = max(length(d.xz), 1e-5);
        float3 east = float3(-d.z / h, 0.0, d.x / h);
        float3 north = float3(-d.y * d.x / h, h, -d.y * d.z / h);
        float3 t = encoded * 2.0 - 1.0;
        return normalize(t.x * east + t.y * north + t.z * d);
    }

    // The relief's height (m) at uv, B-spline bicubic from four bilinear taps at mip `lod` (Sigg & Hadwiger): smooth slopes from 16-bit
    // heights — a grazing Sun shows every step of a stored normal's quantisation, and every kink of a bilinear height (S6 T2).
    float ReliefHeight(float2 uv, float lod)
    {
        float2 size = _SurfaceHeight_TexelSize.zw / exp2(lod);
        float2 st = uv * size - 0.5;
        float2 i = floor(st);
        float2 f = st - i;
        float2 f2 = f * f, f3 = f2 * f;
        float2 w0 = (-f3 + 3.0 * f2 - 3.0 * f + 1.0) / 6.0;
        float2 w1 = (3.0 * f3 - 6.0 * f2 + 4.0) / 6.0;
        float2 w2 = (-3.0 * f3 + 3.0 * f2 + 3.0 * f + 1.0) / 6.0;
        float2 w3 = f3 / 6.0;
        float2 s0 = w0 + w1, s1 = w2 + w3;
        float2 p0 = (i - 0.5 + w1 / s0) / size;
        float2 p1 = (i + 1.5 + w3 / s1) / size;
        float a = SAMPLE_TEXTURE2D_LOD(_SurfaceHeight, sampler_SurfaceHeight, float2(p0.x, p0.y), lod).r;
        float b = SAMPLE_TEXTURE2D_LOD(_SurfaceHeight, sampler_SurfaceHeight, float2(p1.x, p0.y), lod).r;
        float c = SAMPLE_TEXTURE2D_LOD(_SurfaceHeight, sampler_SurfaceHeight, float2(p0.x, p1.y), lod).r;
        float d = SAMPLE_TEXTURE2D_LOD(_SurfaceHeight, sampler_SurfaceHeight, float2(p1.x, p1.y), lod).r;
        float h = s0.y * (s0.x * a + s1.x * b) + s1.y * (s0.x * c + s1.x * d);
        return _SurfaceHeightRange.x + _SurfaceHeightRange.y * h;
    }

    // The relief's tangent-space normal (east, north, up) at uv from the heights' central differences one texel apart at `lod`.
    float3 ReliefTangentNormal(float2 uv, float latitude, float lod)
    {
        float2 texel = _SurfaceHeight_TexelSize.xy * exp2(lod);
        float east = ReliefHeight(uv + float2(texel.x, 0.0), lod) - ReliefHeight(uv - float2(texel.x, 0.0), lod);
        float north = ReliefHeight(uv + float2(0.0, texel.y), lod) - ReliefHeight(uv - float2(0.0, texel.y), lod);
        float radius = _SurfaceHeightRange.z;
        float metresEast = 2.0 * texel.x * TWO_PI * radius * max(cos(latitude), 1e-3);
        float metresNorth = 2.0 * texel.y * PI * radius;
        return normalize(float3(-east / metresEast, -north / metresNorth, 1.0));
    }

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

        float3 albedo = pow(max(SAMPLE_TEXTURE2D_GRAD(_SurfaceDay, sampler_SurfaceDay, uv, dx, dy).rgb, 1e-4), _SurfaceContrast) * _SurfaceTint.rgb * _SurfaceScale;

        // Relief from the height data (airless bodies): the shading normal; the sphere's normal stays the geometric one. From the
        // 16-bit heights where there are any (bicubic, at the mip the pixel's footprint asks for), else the stored normals.
        float3 sN = gN;
        float reliefLod = max(0.0, log2(max(length(dx * _SurfaceHeight_TexelSize.zw), length(dy * _SurfaceHeight_TexelSize.zw))));
        [branch] if (_HasSurfaceHeight > 0.5)
        {
            float3 t = ReliefTangentNormal(uv, asin(clamp(bodyN.y, -1.0, 1.0)), reliefLod);
            sN = mul(ReliefNormal(bodyN, t * 0.5 + 0.5), (float3x3)_BodyFromScene);
        }
        else if (_HasSurfaceNormal > 0.5)
        {
            float3 encoded = SAMPLE_TEXTURE2D_GRAD(_SurfaceNormal, sampler_SurfaceNormal, uv, dx, dy).rgb;
            sN = mul(ReliefNormal(bodyN, encoded), (float3x3)_BodyFromScene);
        }
        float3 emission = SAMPLE_TEXTURE2D_GRAD(_SurfaceNight, sampler_SurfaceNight, uv, dx, dy).rgb;

        // Water: Blue Marble oceans are dark and blue-dominant (SurfaceWater.hlsl: the one coast the near sea and the site's patch use
        // too); the land brought to its true reflectance.
        float water = _HasOcean * SpatiumMapWater(albedo);
        albedo = SpatiumLandAlbedo(albedo, water, _LandGain);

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
        // The sea's wave pattern at the hit point (body-fixed, wrapped on the CPU) and the pixel's footprint on it.
        float2 oceanP = OceanPattern(hitScene);
        float oceanFootprint = max(length(ddx(oceanP)), length(ddy(oceanP)));

        // The close-up ground work runs only where it shows (within tens of kilometres of the camera, over an anchored
        // site's body); from orbit every ground pixel skips it.
        // ...and wherever the anchored site's own coast is drawn, from any height (S6 T9: climbing past 15 km the map's half-kilometre
        // water mask took over round the site and the land beside the site's ground patch turned to sea — a square seam).
        bool nearSite = _DetailStrength > 0.0 && length(_DetailOriginAbsolute + planeMetres) < _CoastRange;
        [branch] if (detailFade > 0.0 || localWeight > 0.0 || nearSite)
        {
            float3 nearTexel = SAMPLE_TEXTURE2D_GRAD(_DetailNear, sampler_DetailNear, localMetres / 16.0, localDx / 16.0, localDy / 16.0).rgb;
            float3 farTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, localMetres / 1024.0, localDx / 1024.0, localDy / 1024.0).rgb;
            float3 midTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, localMetres / 173.0 + 0.37, localDx / 173.0, localDy / 173.0).rgb;
            // PlanetGroundAlbedo.hlsl (shared with the site's ground patch, which meets this colour at its rim).
            albedo = PlanetLocalGround(albedo, water, tGround, detailFade, nearTexel, farTexel, midTexel,
                _DetailOriginAbsolute + planeMetres, _CoastRange, _Time.y);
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
        // Near the ground the sea is the same sea as the near ocean surface: the waves' slopes tilt the glint normal and what they
        // filter away roughens it (the glitter path widens with distance); far away it is the map's flat, rough sea as before.
        float3 wN = gN;
        float oceanStrength = _SpatiumOceanParams.z;
        [branch] if (oceanStrength > 0.0 && water > 0.01)
        {
            OceanSample wave = OceanEvaluate(oceanP, oceanFootprint);
            wN = normalize(gN - oceanStrength * (wave.slope.x * _SpatiumOceanFrame0.xyz + wave.slope.y * _SpatiumOceanFrame1.xyz));
            a = lerp(a, sqrt(0.0009 + 2.0 * wave.variance), oceanStrength);
        }
        float3 radiance = 0;

        for (uint i = 0; i < _CelestialLightCount; i++)
        {
            CelestialBodyData light = _CelestialBodyDatas[i];
            float3 L = -light.forward.xyz;
            float NdotL = dot(sN, L);

        #ifdef LOCAL_SKY
            // An airless ground takes the Sun's light directly (HDRP's ground-irradiance table is built for an atmosphere and
            // comes out near black for zero air).
            // (with the unresolved relief's roll-off at the terminator: LunarPhotometry.hlsl, shared with the near patches)
            float3 irradiance = light.color.rgb * (_Airless > 0.5 ? LunarRoughIncidence(NdotL).xxx : SampleGroundIrradianceTexture(NdotL));
        #else
            float3 irradiance = light.color.rgb * saturate(NdotL);
        #endif

            float3 surface = INV_PI * albedo * irradiance * (1.0 - cloudShadow);
            // Airless regolith: lunar-Lambert with the opposition surge (LunarPhotometry.hlsl), as on the terrain patches.
            surface *= LunarReflectanceFactor(_Airless > 0.5 ? LunarRoughIncidence(NdotL) : saturate(NdotL), saturate(dot(sN, V)), acos(clamp(dot(L, V), -1.0, 1.0)),
                _LunarPhotometry, _LunarPhotometry * _OppositionAmplitude, _OppositionWidth);

            // Sun glint on water (GGX lobe with Schlick Fresnel; the sea is rough at this scale).
            // Safe: at the antisolar point (night, looking straight down) L + V vanishes and a NaN would black out the frame through bloom.
            float3 H = SafeNormalize(L + V);
            float nh = saturate(dot(wN, H));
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
        float ndv = saturate(dot(wN, V));
        float skyFresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
        float3 skyTint = lerp(float3(0.010, 0.024, 0.055), float3(0.034, 0.044, 0.056), pow(1.0 - ndv, 3.0));
        radiance += (1.0 - cloud) * water * skyFresnel * skyTint * light0Color * saturate(NdotL0 * 3.0 + 0.2);

        radiance *= _Airless > 0.5 ? _SkyRadianceCalibration : 1.0;

        // The companion's light on this body (earthshine on the Moon's night side): a faint second light, Lambert.
        radiance += INV_PI * albedo * _CompanionIrradiance * saturate(dot(sN, _CompanionDirection.xyz)) * _HasCompanion * (1.0 - cloud);

        // City lights: only on the night side, hidden under cloud.
        float night = smoothstep(0.08, -0.12, NdotL0);
        radiance += emission * emission * (_NightIntensity * night * (1.0 - cloud));

        return radiance;
    }

    // The companion body seen along the ray -V: a sphere of angular radius asin(w) about _CompanionDirection, its own maps, lit
    // by the Sun (light 0), lunar-Lambert when airless, a thin limb of air when it has an atmosphere. Coverage is antialiased.
    // The map coordinates and their derivatives are computed for every pixel (gradients are not allowed in the branches).
    float3 ShadeCompanion(float3 V, out float coverage)
    {
        float3 R = -V;
        float3 c = _CompanionDirection.xyz;
        float sinA = max(_CompanionDirection.w, 1e-6);
        float b = dot(R, c);
        float disc = b * b - (1.0 - sinA * sinA);
        float t = b - sqrt(max(disc, 0.0));
        float3 n = normalize(R * t - c);
        float3 bodyN = mul((float3x3)_CompanionFromScene, n);
        float2 uv, dx, dy;
        EquirectUV(bodyN, uv, dx, dy);

        float angle = acos(clamp(b, -1.0, 1.0));
        float pixel = max(length(fwidth(R)), 1e-6);
        coverage = _HasCompanion * step(0.0, b) * saturate((asin(sinA) - angle) / pixel + 0.5);
        float3 radiance = 0;
        [branch] if (coverage > 0.0)
        {
            float3 albedo = pow(max(SAMPLE_TEXTURE2D_GRAD(_CompanionDay, sampler_CompanionDay, uv, dx, dy).rgb, 1e-4), _CompanionContrast) * _CompanionTint.rgb * _CompanionScale;
            float3 sn = n;
            [branch] if (_CompanionHasNormal > 0.5)
            {
                float3 encoded = SAMPLE_TEXTURE2D_GRAD(_CompanionNormal, sampler_CompanionNormal, uv, dx, dy).rgb;
                sn = mul(ReliefNormal(bodyN, encoded), (float3x3)_CompanionFromScene);
            }

            float cloud = _CompanionHasClouds * SAMPLE_TEXTURE2D_GRAD(_CompanionClouds, sampler_CompanionClouds, uv, dx, dy).r;
            albedo = lerp(albedo, float3(0.8, 0.8, 0.8), cloud);
            float3 L = _CelestialLightCount > 0 ? -_CelestialBodyDatas[0].forward.xyz : float3(0, 1, 0);
            float3 sunColor = _CelestialLightCount > 0 ? _CelestialBodyDatas[0].color.rgb : float3(0, 0, 0);
            float mu0 = saturate(dot(sn, L));
            float mu = saturate(dot(sn, V));
            radiance = INV_PI * albedo * sunColor * mu0
                * LunarReflectanceFactor(mu0, mu, acos(clamp(dot(L, V), -1.0, 1.0)), _CompanionLunar, _CompanionLunar * _OppositionAmplitude, _OppositionWidth);
            // A thin limb of air, brightest where the Sun grazes it.
            float limb = pow(1.0 - saturate(dot(n, V)), 3.0) * saturate(dot(n, L) * 1.5 + 0.35);
            radiance += _CompanionAtmosphere * limb * float3(0.10, 0.22, 0.55) * INV_PI * sunColor;
            radiance *= _SkyRadianceCalibration;
        }

        return radiance;
    }

    float4 RenderSky(Varyings input)
    {
        const float R = _PlanetaryRadius;
        const float3 V = GetSkyViewDirWS(input.positionCS.xy);
        const bool renderSunDisk = _RenderSunDisk != 0;
        float3 N; float r;
        float companionCoverage;
        float3 companion = ShadeCompanion(V, companionCoverage);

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
            // V points towards the camera. The companion hides the stars behind it.
            float3 stars = SAMPLE_TEXTURECUBE_LOD(_StarMap, sampler_StarMap, mul((float3x3)_StarsFromScene, -V), 0).rgb;
            radiance += lerp(_StarIntensity * stars, companion, companionCoverage);
        }

        float3 skyColor = 0, skyOpacity = 0;

        // An airless planet has no atmosphere to evaluate (HDRP's tables still attenuate with zero densities).
        [branch] if (_Airless < 0.5)
        {
        #ifdef LOCAL_SKY
            if (rayIntersectsAtmosphere)
                EvaluatePbrAtmosphere(_PBRSkyCameraPosPS, V, tFrag, renderSunDisk, skyColor, skyOpacity);
        #else
            if (lookAboveHorizon)
                EvaluateDistantAtmosphere(-V, skyColor, skyOpacity);
        #endif
        }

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
