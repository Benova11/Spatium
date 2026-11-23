// The exhaust column (S6 T10): the climbing vehicle's cooled exhaust and condensation left in the air as one continuous column, drawn as
// a strip along its axis that the vertex stage turns to the camera (ExhaustColumnPresenter records the axis: two vertices per point, uv0 =
// side, when it formed, σ₀, side-on thickness where it formed; uv1.x = altitude). Each pixel integrates the column's Gaussian density
// across its view ray: optical depth τ = τ₀·(σ₀/σ)·exp(−d²/σ²)/sin θ (the same exhaust spread wider is thinner; brighter looking along it),
// eroded into eddies the size of the column by the billow noise.
//
// Age (the frame's _ColumnTime − when it formed) widens it (σ = σ₀ + a√age·(1 + h/c) + b·age) and carries it with the wind at its
// altitude (three knots: the ground, the jet stream, high up) — the column shears and kinks over minutes and fades (_ColumnShape.y).
//
// Light: the Sun as it reaches the column's own altitude (vertex stage): above the air _SunTop, through the air along the ray toward the
// Sun (Rayleigh and haze, per channel, by the ray's air mass — Kasten–Young above the horizon, through the tangent point below it) and gone
// where that ray passes under the ground (the Earth's shadow, softened by the low haze). So at dusk the column high up stays sunlit — white,
// then gold and pink as its ray grazes lower — over ground already in shadow (the "twilight phenomenon"). The lit side faces the Sun, the
// far side is in the column's own shade, thin edges scatter forward; the sky's diffuse light (_SpatiumAirSky, less of it higher up) and
// the plume's glow near the vehicle fill. Premultiplied "over", pre-exposed.
Shader "Spatium/FX/ExhaustColumn"
{
    Properties
    {
        [NoScaleOffset] _Noise("Billow noise (3-D, tileable: R coarse, G fine)", 3D) = "white" {}
        _EddyScale("Eddy size (σ per noise tile)", Float) = 3.0
        _Erosion("Edge erosion by the eddies", Range(0, 1)) = 0.55
        _Forward("Forward-scatter asymmetry g", Range(0, 0.95)) = 0.55
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+38" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);

            // Globals (the sky adapter and the effect lighting).
            float4 _SpatiumSunDirection;
            float4 _SpatiumAirSky;
            float4 _SpatiumPlumeLight;
            float4 _SpatiumPlumeColor;
            float4 _SpatiumPlanetCentre;

            CBUFFER_START(UnityPerMaterial)
            float _EddyScale;
            float _Erosion;
            float _Forward;
            float _ColumnTime;
            float4 _WindLow;
            float4 _WindJet;
            float4 _WindHigh;
            float4 _Spread;
            float4 _ColumnShape;
            float4 _SunTop;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 tangentOS : NORMAL;
                float4 shape : TEXCOORD0;   // side, formed at (s), σ₀ (m), thickness side on where it formed
                float4 height : TEXCOORD1;  // altitude (m)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionRWS : TEXCOORD0;
                float4 column : TEXCOORD1;          // across (−1 … 1), σ (m), τ at the axis side on, 1/sin θ
                float3 sideWS : TEXCOORD2;
                float3 sun : TEXCOORD3;             // the Sun's light reaching this altitude, rgb lux
                float4 axisAbs : TEXCOORD4;         // the axis point (absolute scene), altitude
                float age : TEXCOORD5;              // s since it formed
            };

            float3 WindAt(float altitude)
            {
                // Piecewise linear between the knots (w: their altitudes), held beyond the last.
                float a = saturate((altitude - _WindLow.w) / max(_WindJet.w - _WindLow.w, 1.0));
                float b = saturate((altitude - _WindJet.w) / max(_WindHigh.w - _WindJet.w, 1.0));
                return altitude < _WindJet.w ? lerp(_WindLow.xyz, _WindJet.xyz, a) : lerp(_WindJet.xyz, _WindHigh.xyz, b);
            }

            // The Sun's light at a point in the air: above the air _SunTop, reddened through the air mass along the ray toward the Sun,
            // and shadowed where that ray passes under the ground.
            float3 SunAt(float3 positionAbs, float altitude)
            {
                float3 L = normalize(_SpatiumSunDirection.xyz);
                float3 fromCentre = positionAbs - _SpatiumPlanetCentre.xyz;
                float r = length(fromCentre);
                float ground = r - altitude;
                float sinE = dot(fromCentre / max(r, 1.0), L);
                const float H = 8500.0;
                float lowest, mass;
                if (sinE >= 0.0)
                {
                    float degrees = asin(sinE) * (180.0 / PI);
                    lowest = altitude;
                    mass = exp(-altitude / H) / (sinE + 0.50572 * pow(degrees + 6.07995, -1.6364));
                }
                else
                {
                    // Through the tangent point and on out of the air: both halves of the grazing column (√(πR/2H) each).
                    lowest = r * sqrt(saturate(1.0 - sinE * sinE)) - ground;
                    mass = 2.0 * sqrt(PI * ground / (2.0 * H)) * exp(-max(lowest, 0.0) / H);
                }

                // Zenith optical depths: Rayleigh (λ⁻⁴) and a grey haze.
                float3 tau = float3(0.050, 0.098, 0.224) + 0.06;
                float shadow = smoothstep(500.0, 5000.0, lowest);
                return _SunTop.rgb * exp(-tau * min(mass, 80.0)) * shadow;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float side = input.shape.x;
                float age = max(0.0, _ColumnTime - input.shape.y);
                float altitude = input.height.x;
                float sigma0 = input.shape.z;
                float sigma = sigma0 + _Spread.x * sqrt(age) * (1.0 + altitude / max(_Spread.z, 1.0)) + _Spread.y * age;

                float3 axisOS = input.positionOS + WindAt(altitude) * age;
                float3 axisRWS = TransformObjectToWorld(axisOS);
                float3 tangent = normalize(TransformObjectToWorldDir(input.tangentOS));
                float3 view = normalize(axisRWS);    // camera-relative: the camera is at the origin
                float3 across = cross(tangent, view);
                float sinTheta = length(across);
                across = sinTheta > 1e-3 ? across / sinTheta : normalize(cross(tangent, abs(tangent.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float halfWidth = 3.0 * sigma;
                float3 positionRWS = axisRWS + across * side * halfWidth;

                // Mass conservation across: the same exhaust spread wider is thinner; it fades with age and thins high up, where little of
                // the vapour condenses.
                float tau0 = input.shape.w * (sigma0 / sigma) * exp(-age / max(_ColumnShape.y, 1.0))
                             * exp(-max(0.0, altitude - _ColumnShape.z) / max(_ColumnShape.w, 1.0));

                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionRWS = positionRWS;
                output.column = float4(side, sigma, tau0, 1.0 / max(sinTheta, 0.25));
                output.sideWS = across;
                float3 axisAbs = GetAbsolutePositionWS(axisRWS);
                output.sun = SunAt(axisAbs, altitude);
                output.axisAbs = float4(axisAbs, altitude);
                output.age = age;
                return output;
            }

            float Phase(float g, float cosine)
            {
                // Henyey–Greenstein relative to isotropic.
                return (1.0 - g * g) / pow(max(1e-3, 1.0 + g * g - 2.0 * g * cosine), 1.5);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float u = input.column.x;
                float sigma = input.column.y;
                float d = u * 3.0;
                float tau = input.column.z * exp(-d * d) * input.column.w;

                // Eddies the size of the column: the billow field at the axis point and across it, drifting slowly; ragged at the edges,
                // lumpy in the core.
                float3 p = (input.axisAbs.xyz + input.sideWS * (u * 3.0 * sigma)) / (_EddyScale * sigma);
                float big = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p + float3(0.0, _ColumnTime * 0.002, 0.0), 0).r;
                float fine = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p * 2.7 + 0.31, 0).g;
                float billow = saturate(0.7 * big + 0.3 * fine);
                // Lumps along the column at a few times its width (the puffs a rising, mixing column breaks into).
                float lumps = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, input.axisAbs.xyz / (_EddyScale * 4.0 * sigma) + 0.57, 0).r;
                float edge = saturate(abs(u));
                float erosion = _Erosion * (1.0 - billow) * (0.35 + 0.65 * edge);
                tau *= saturate((billow * 1.35 + 0.15) - erosion) * 1.2 * lerp(0.45, 1.5, lumps);
                // The newest metres are still the hot plume's (transparent): the column thickens in over its first moments.
                tau *= smoothstep(0.0, 0.6, input.age);
                float alpha = 1.0 - exp(-min(tau, 12.0));
                if (alpha < 1e-3)
                {
                    discard;
                }

                // The column's face toward the viewer at this offset: across the axis and toward the eye.
                float3 toEye = -normalize(input.positionRWS);
                float3 normal = normalize(input.sideWS * u + toEye * sqrt(saturate(1.0 - u * u)));
                float3 L = normalize(_SpatiumSunDirection.xyz);
                // Thick: the lit side bright, the far side in its own shade (wrapped: light diffuses round it); thin: forward scatter.
                float lit = pow(saturate(dot(normal, L) * 0.55 + 0.45), 1.6) * (0.7 + 0.3 * billow);
                float thin = 0.35 + 0.65 * min(Phase(_Forward, dot(-L, toEye)), 6.0) * 0.35;
                float thickness = saturate(tau * 0.6);
                float sunScatter = lerp(thin, lit, thickness);
                float3 up = normalize(input.axisAbs.xyz - _SpatiumPlanetCentre.xyz);
                float skyShare = exp(-input.axisAbs.w / 9000.0) * (0.55 + 0.45 * dot(normal, up));
                float3 light = input.sun * sunScatter + _SpatiumAirSky.rgb * skyShare * (0.8 + 0.2 * billow);

                // The plume's glow near the vehicle (as the smoke takes it).
                float3 toPlume = _SpatiumPlumeLight.xyz - GetAbsolutePositionWS(input.positionRWS);
                float r2 = dot(toPlume, toPlume);
                light += _SpatiumPlumeColor.rgb * _SpatiumPlumeLight.w / (r2 + sigma * sigma * 4.0);

                float3 radiance = _SunTop.w * INV_PI * light;
                return float4(radiance * alpha * GetCurrentExposureMultiplier(), alpha);
            }
            ENDHLSL
        }
    }
}
