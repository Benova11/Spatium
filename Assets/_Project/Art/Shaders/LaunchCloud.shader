// The launch cloud (S6 T9): one continuous, turbulent bank of deluge steam and exhaust, ray-marched through the volumes
// LaunchCloud.compute rebuilds from the cloud's lobes every frame. Drawn on the cloud's box (a unit cube scaled to the volume, back
// faces, no depth test: one fragment per pixel whether the camera is outside or inside it); each fragment marches its own ray from the
// camera, clipped to the box and to the opaque scene's depth (soft against the ground and the towers).
//
// Density: the lobes' smooth coarse field (_Density.x), eroded by a tileable billow noise (_Noise: inverted Worley, cauliflower) in the
// cloud's space, boiling slowly — eroded hard where the coarse field is thin (ragged, lumpy edges, sharp sunlit tops), little in the core.
// Light (_Light: the transmittances toward the Sun, the plume and the sky, marched through the coarse field by the compute pass):
// the Sun through the air (_SpatiumAirSun, lux; reddened low and gone at night) with a two-lobe phase (bright forward through thin
// edges, a back-scattering lobe for the sunlit faces) and Wrenninge's multiple-scattering octaves (pow(T, aⁱ), so the shadowed folds
// are deep but not black); the sky (_SpatiumAirSky) from above; the plume as a point source inside the cloud
// (_SpatiumPlumeLight: absolute scene position and candela) — the bank lit orange from within; the floodlights near the pad.
// Folds the coarse field cannot resolve are darkened by the billow noise itself. Premultiplied "over", pre-exposed.
//
// A depth prepass writes the depth where the cloud turns opaque (optical depth 3), so the plume drawn after it is hidden behind the
// bank and shows in front of it.
Shader "Spatium/FX/LaunchCloud"
{
    Properties
    {
        [NoScaleOffset] _Noise("Billow noise (3-D, tileable: R coarse, G fine)", 3D) = "white" {}
        _Steps("March steps", Float) = 56
        _Extinction("Extinction at full density (per m)", Float) = 0.06
        _DensityGain("Coarse field gain", Float) = 1.6
        _Erosion("Edge erosion by the billows", Range(0, 1)) = 0.75
        _BillowScale("Billow size (m per noise tile)", Float) = 160
        _FineScale("Fine billows (m per noise tile)", Float) = 55
        _Albedo("Steam albedo (linear)", Color) = (0.96, 0.955, 0.95, 1)
        _ExhaustAlbedo("Young exhaust albedo (linear)", Color) = (0.62, 0.58, 0.54, 1)
        _MultiScatter("Multiple-scattering gain", Float) = 2.6
        _FoldShade("Fold darkening by the billows", Range(0, 1)) = 0.45
        _PlumeSoftening("Plume light softening radius (m)", Float) = 18
        _Turbulence("Billow churn (noise tiles per second)", Float) = 0.004
        _BoxMin("Box minimum (cloud-local m)", Vector) = (0, 0, 0, 0)
        _BoxSize("Box size (m)", Vector) = (1, 1, 1, 0)
    }

    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11 vulkan metal

    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

    TEXTURE3D(_Noise);
    SAMPLER(sampler_Noise);
    TEXTURE3D(_Density);
    TEXTURE3D(_Light);
    SAMPLER(sampler_linear_clamp);

    float4 _SpatiumSunDirection;
    float4 _SpatiumAirSun;
    float4 _SpatiumAirSky;
    float4 _SpatiumPlumeLight;
    float4 _SpatiumPlumeColor;
    float4 _SpatiumSiteLight;

    CBUFFER_START(UnityPerMaterial)
    float _Steps;
    float _Extinction;
    float _DensityGain;
    float _Erosion;
    float _BillowScale;
    float _FineScale;
    float4 _Albedo;
    float4 _ExhaustAlbedo;
    float _MultiScatter;
    float _FoldShade;
    float _PlumeSoftening;
    float _Turbulence;
    float4 _BoxMin;
    float4 _BoxSize;
    CBUFFER_END

    struct Attributes
    {
        float3 positionOS : POSITION;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionOS : TEXCOORD0;
        float3 positionRWS : TEXCOORD1;
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        float3 positionRWS = TransformObjectToWorld(input.positionOS);
        output.positionCS = TransformWorldToHClip(positionRWS);
        output.positionOS = input.positionOS;
        output.positionRWS = positionRWS;
        return output;
    }

    // The ray camera → this back face as o + t·d (object space, t 0 … 1): where it enters the box, where the opaque scene stops it.
    bool RaySpan(Varyings input, out float3 o, out float3 d, out float tStart, out float tEnd)
    {
        o = TransformWorldToObject(float3(0, 0, 0));
        d = input.positionOS - o;
        float3 inv = 1.0 / (abs(d) > 1e-6 ? d : 1e-6);
        float3 t0 = (-0.5 - o) * inv, t1 = (0.5 - o) * inv;
        float3 tMin = min(t0, t1);
        tStart = max(max(max(tMin.x, tMin.y), tMin.z), 0.0);
        float sceneEye = LinearEyeDepth(LoadCameraDepth(uint2(input.positionCS.xy)), _ZBufferParams);
        float fragmentEye = LinearEyeDepth(input.positionRWS, UNITY_MATRIX_V);
        tEnd = min(1.0, sceneEye / max(fragmentEye, 1e-4));
        return tEnd > tStart;
    }

    // The cloud's density at uvw (box 0..1): the lobes' coarse field eroded by the billows; also the coarse value, the billow field and its
    // large octave (the lighting reuses them). One home for the march and the entry's bisection.
    void CloudDensity(float3 uvw, float churn, out float base, out float billow, out float big, out float rho)
    {
        base = saturate(SAMPLE_TEXTURE3D_LOD(_Density, sampler_linear_clamp, uvw, 0).x * _DensityGain);
        billow = 0.0;
        big = 0.0;
        rho = 0.0;
        [branch] if (base >= 0.01)
        {
            float3 local = _BoxMin.xyz + uvw * _BoxSize.xyz;
            big = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, local / _BillowScale - float3(0.0, churn, 0.0), 0).r;
            float fine = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, local / _FineScale - float3(0.37 * churn, 1.6 * churn, 0.0), 0).g;
            billow = smoothstep(0.2, 0.85, 0.8 * big + 0.2 * fine);
            // Ragged where the field is thin, solid in the core; the eroded edge is crisp (a billow's sunlit top is a hard line).
            float erosion = _Erosion * (1.0 - billow) * (1.0 - 0.5 * base);
            rho = smoothstep(0.0, 0.3, (base - erosion) / max(1.0 - erosion, 0.05));
        }
    }

    float Coarse(float3 uvw)
    {
        return saturate(SAMPLE_TEXTURE3D_LOD(_Density, sampler_linear_clamp, uvw, 0).x * _DensityGain);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }

        // The opaque core's depth, before the transparents: the plume (drawn after) is hidden where the bank stands in front of it.
        Pass
        {
            Name "TransparentDepthPrepass"
            Tags { "LightMode" = "TransparentDepthPrepass" }

            ZWrite On
            ZTest LEqual
            Cull Front
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth

            float FragDepth(Varyings input) : SV_Depth
            {
                float3 o, d;
                float tStart, tEnd;
                if (!RaySpan(input, o, d, tStart, tEnd))
                {
                    discard;
                }

                const float n = 24.0;
                float dt = (tEnd - tStart) / n;
                float metres = dt * length(input.positionRWS);
                float tau = 0.0;
                [loop]
                for (float i = 0.5; i < n; i += 1.0)
                {
                    float t = tStart + i * dt;
                    tau += Coarse(o + d * t + 0.5) * _Extinction * 0.7 * metres;
                    if (tau > 3.0)
                    {
                        float4 clip = TransformWorldToHClip(input.positionRWS * t);
                        return clip.z / clip.w;
                    }
                }

                discard;
                return 0.0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float HenyeyGreenstein(float g, float cosine)
            {
                float g2 = g * g;
                return (1.0 - g2) / (4.0 * PI * pow(max(1e-4, 1.0 + g2 - 2.0 * g * cosine), 1.5));
            }

            // Two lobes (forward through thin edges, back toward the light for the lit faces) and three multiple-scattering octaves.
            float Scatter(float transmittance, float cosine)
            {
                float sum = 0.0, b = 1.0, g = 1.0;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    float phase = 0.55 * HenyeyGreenstein(0.6 * g, cosine) + 0.45 * HenyeyGreenstein(-0.3 * g, cosine);
                    sum += b * pow(max(transmittance, 1e-5), exp2(-1.2 * i)) * phase;
                    b *= 0.42;
                    g *= 0.5;
                }

                return sum * _MultiScatter;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 o, d;
                float tStart, tEnd;
                if (!RaySpan(input, o, d, tStart, tEnd))
                {
                    discard;
                }

                float3 rayRWS = input.positionRWS;
                float rayLength = length(rayRWS);
                float3 toEye = -rayRWS / max(rayLength, 1e-4);
                float3 toSun = normalize(_SpatiumSunDirection.xyz);
                float cosSun = dot(-toSun, toEye);
                float3 sunLux = _SpatiumAirSun.rgb;
                float3 skyLux = _SpatiumAirSky.rgb;

                float n = _Steps;
                float dt = (tEnd - tStart) / n;
                float metres = dt * rayLength;
                float churn = _Time.y * _Turbulence;
                // The Sun's direction in the cloud's own axes (its box is unrotated in them; the object matrix carries the scale only).
                float3 toSunLocal = normalize(mul((float3x3)UNITY_MATRIX_I_M, toSun) * _BoxSize.xyz);

                // Fixed sample positions (S6 T10). The per-pixel jitter this march had (interleaved gradient noise) is never accumulated —
                // the camera has no TAA, and a paused frame or a screenshot is one frame — so it stippled every edge of the bank. Instead,
                // where the ray first meets the cloud the edge is found by bisection and that first step is integrated from it: the
                // silhouette and the sunlit tops are smooth lines, neither dither nor step-sized terraces.
                float3 radiance = 0.0;
                float transmittance = 1.0;
                bool entered = false;
                [loop]
                for (float i = 0.0; i < n; i += 1.0)
                {
                    float t = tStart + (i + 0.5) * dt;
                    float3 uvw = o + d * t + 0.5;
                    float base, billow, big, rho;
                    CloudDensity(uvw, churn, base, billow, big, rho);
                    [branch]
                    if (rho <= 0.0)
                    {
                        continue;
                    }

                    float segment = metres;
                    [branch]
                    if (!entered)
                    {
                        entered = true;
                        float lo = max(tStart, t - dt), hi = t;
                        [unroll]
                        for (int k = 0; k < 5; k++)
                        {
                            float mid = 0.5 * (lo + hi);
                            float b2, w2, g2, r2;
                            CloudDensity(o + d * mid + 0.5, churn, b2, w2, g2, r2);
                            if (r2 > 0.0) hi = mid; else lo = mid;
                        }

                        // From the entry to this step's far end, shaded at the middle of that span.
                        float entry = 0.5 * (lo + hi);
                        float tFar = t + 0.5 * dt;
                        segment = (tFar - entry) * rayLength;
                        t = 0.5 * (entry + tFar);
                        uvw = o + d * t + 0.5;
                        CloudDensity(uvw, churn, base, billow, big, rho);
                        rho = max(rho, 0.02);
                    }

                    float4 coarse = SAMPLE_TEXTURE3D_LOD(_Density, sampler_linear_clamp, uvw, 0);
                    float3 local = _BoxMin.xyz + uvw * _BoxSize.xyz;
                    float sigma = rho * _Extinction;
                    float4 shade = SAMPLE_TEXTURE3D_LOD(_Light, sampler_linear_clamp, uvw, 0);
                    // The folds between billows hold less light than the coarse field says.
                    float fold = lerp(1.0 - _FoldShade, 1.0, billow);
                    // A billow's own shadow: the billow field a few metres toward the Sun — where it swells there, this point is in the
                    // lee of a cauliflower lobe (crisp sunlit tops, dark folds below them; the coarse light volume is too coarse for it).
                    float ahead = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (local + toSunLocal * 0.06 * _BillowScale) / _BillowScale - float3(0.0, churn, 0.0), 0).r;
                    float selfShadow = exp(-6.0 * max(0.0, ahead - big) * base);

                    float3 light = sunLux * Scatter(shade.x * fold * selfShadow, cosSun);
                    light += skyLux * (0.25 + 0.75 * shade.z) * fold * (0.9 / PI);

                    float3 sampleRWS = rayRWS * t;
                    float3 toPlume = _SpatiumPlumeLight.xyz - GetAbsolutePositionWS(sampleRWS);
                    float r2 = dot(toPlume, toPlume);
                    float plume = _SpatiumPlumeLight.w / (r2 + _PlumeSoftening * _PlumeSoftening);
                    light += _SpatiumPlumeColor.rgb * plume * Scatter(shade.y * fold, dot(-toPlume * rsqrt(max(r2, 1e-4)), toEye));

                    float3 toSite = _SpatiumSiteLight.xyz - GetAbsolutePositionWS(sampleRWS);
                    light += _SpatiumSiteLight.w * float3(1.0, 0.92, 0.82) * exp(-dot(toSite, toSite) / (420.0 * 420.0)) * fold * (0.6 / PI);

                    float3 albedo = lerp(_ExhaustAlbedo.rgb, _Albedo.rgb, saturate(coarse.y * 3.0));
                    float stepTransmittance = exp(-sigma * segment);
                    radiance += transmittance * albedo * light * (1.0 - stepTransmittance);
                    transmittance *= stepTransmittance;
                    if (transmittance < 0.01)
                    {
                        break;
                    }
                }

                float alpha = 1.0 - transmittance;
                if (alpha < 1e-3)
                {
                    discard;
                }

                return float4(radiance * GetCurrentExposureMultiplier(), alpha);
            }
            ENDHLSL
        }
    }
}
