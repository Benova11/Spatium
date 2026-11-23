// Engine exhaust plume (Sprint 6 T2): a volume, not a shell. Additive, unlit, pre-exposed. Drawn on a bounding cone (uv.y = 0 at the
// nozzle exit, 1 at the tip; uv.x around; uv2 = the exit radius and the sea-level length, m) whose vertex stage sizes it to the plume
// it holds this frame; each pixel then integrates the plume analytically along its view ray: a Gaussian jet of width σ(a) about the
// axis (a metres downstream), whose line integral at the ray's closest approach d is exp(−d²/σ²)·σ√π/sin θ — the plume's own brightness
// side on, brighter looking along it. Back faces only, so each pixel is counted once (inside the plume too).
//
// Along the jet: the potential core (a few exit diameters of white-hot gas), the afterburning mixing layer (orange, the methalox
// fuel-rich exhaust burning in air) decaying into a long luminous tail, and near sea level the Mach diamonds — the shock cells of a
// near-ideally expanded jet, spaced about one exit diameter apart, fading downstream. As the air thins (_Vacuum → 1, set by
// EnginePlumeView from the ambient pressure) the jet is under-expanded: it balloons just past the exit (_Expansion), the diamonds
// stretch and fade, the tail lengthens (_LengthScale) and the colour turns to the faint blue-violet of a flame with no air to burn in.
// _Intensity is the core's luminance side on (nits); _MaxExposed caps the exposed value so the camera's bloom sees a clipped
// highlight, not 10⁵ times white (the vehicle beside it must stay readable). EnginePlumeView drives it through a property block.
Shader "Spatium/FX/Plume"
{
    Properties
    {
        _CoreColor("Core colour", Color) = (1.0, 0.86, 0.62, 1)
        _EdgeColor("Edge colour", Color) = (1.0, 0.42, 0.12, 1)
        _TailColor("Tail colour", Color) = (0.95, 0.32, 0.10, 1)
        _VacuumCoreColor("Vacuum core colour", Color) = (0.78, 0.8, 1.0, 1)
        _VacuumEdgeColor("Vacuum edge colour", Color) = (0.5, 0.42, 1.0, 1)
        _Vacuum("Vacuum (0 sea level, 1 vacuum)", Range(0, 1)) = 0
        _Intensity("Core luminance side on (nits)", Float) = 60000
        _Level("Level", Range(0, 1)) = 1
        _Expansion("Expansion past the exit (exit radii)", Range(0, 8)) = 0.3
        _LengthScale("Length scale", Range(0.1, 4)) = 1
        _Diamonds("Shock diamonds", Range(0, 1)) = 0.5
        _DiamondSpacing("Diamond spacing at sea level (exit diameters)", Float) = 1.1
        _CoreLength("Potential core length (exit diameters)", Float) = 4
        _Spread("Mixing-layer spread (σ per metre downstream)", Float) = 0.085
        _TailDecay("Tail decay (e-folds over the length)", Float) = 2.6
        _MaxExposed("Exposed value cap (pre-tonemap)", Float) = 12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _CoreColor;
            float4 _EdgeColor;
            float4 _TailColor;
            float4 _VacuumCoreColor;
            float4 _VacuumEdgeColor;
            float _Vacuum;
            float _Intensity;
            float _Level;
            float _Expansion;
            float _LengthScale;
            float _Diamonds;
            float _DiamondSpacing;
            float _CoreLength;
            float _Spread;
            float _TailDecay;
            float _MaxExposed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 shape : TEXCOORD1;   // exit radius, sea-level length (m)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                nointerpolation float2 shape : TEXCOORD1;
            };

            // The plume's length this frame: throttle shortens it, thin air lengthens it.
            float PlumeLength(float baseLength) { return baseLength * lerp(0.4, 1.0, _Level) * _LengthScale; }

            // The jet's width (σ, m) a metres downstream: just past the exit the gas over- or under-expands to its new pressure (the
            // barrel, wide in thin air), then the mixing layer grows linearly.
            float PlumeSigma(float a, float exitRadius)
            {
                float barrel = _Expansion * (1.0 - exp(-a / (2.5 * exitRadius)));
                return exitRadius * (0.62 + barrel) + _Spread * a * (1.0 + 0.6 * _Vacuum);
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            float Noise1(float x)
            {
                float i = floor(x), f = frac(x);
                return lerp(Hash(i), Hash(i + 1.0), f * f * (3.0 - 2.0 * f));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float exitRadius = input.shape.x;
                float plumeLength = PlumeLength(input.shape.y);
                // Rebuild the bounding cone for this frame: 2.4 σ about the axis along the plume's length (and a little past it).
                float a = input.uv.y * plumeLength * 1.08;
                float angle = input.uv.x * 6.2831853;
                float radius = 3.2 * PlumeSigma(a, exitRadius) + 0.05;
                float3 p = float3(cos(angle) * radius, -a, sin(angle) * radius);

                float3 positionRWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionOS = p;
                output.shape = float2(exitRadius, plumeLength);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float exitRadius = input.shape.x;
                float plumeLength = input.shape.y;
                float exitDiameter = 2.0 * exitRadius;

                // The view ray in object space and its closest approach to the axis (the origin, along −Y).
                float3 camera = TransformWorldToObject(float3(0.0, 0.0, 0.0));   // camera-relative rendering: the camera is at the RWS origin
                float3 ray = normalize(input.positionOS - camera);
                float3 axis = float3(0.0, -1.0, 0.0);
                float b = dot(ray, axis);
                float d0 = dot(ray, camera);
                float e = dot(axis, camera);
                float denominator = max(1.0 - b * b, 1e-4);
                float s = max((b * e - d0) / denominator, 0.0);
                float a = e + s * b;
                float3 closest = camera + s * ray;
                float d = length(closest - a * axis);
                float sinTheta = sqrt(denominator);

                float sigma = PlumeSigma(max(a, 0.0), exitRadius);
                float across = exp(-d * d / (sigma * sigma));
                float inside = step(0.0, a) * saturate((plumeLength * 1.05 - a) / (0.25 * plumeLength));
                // Brighter looking along the jet (more of it on the ray), capped: the near end hides the far.
                float path = min(1.0 / sinTheta, 4.0);

                // Along the jet: the core (white-hot, narrow), the mixing layer and the long tail.
                float x = saturate(a / plumeLength);
                float coreLength = _CoreLength * exitDiameter * lerp(1.0, 0.6, _Vacuum);
                float core = exp(-pow(a / coreLength, 2.0)) * exp(-d * d / (0.3 * sigma * sigma));
                float tail = exp(-x * lerp(_TailDecay, _TailDecay * 2.2, _Vacuum)) * smoothstep(0.0, 0.08, x + 0.02);
                // The shock cells: bright knots on the axis about one exit diameter apart near sea level, stretched and fading as the jet
                // under-expands in thinner air.
                float spacing = _DiamondSpacing * exitDiameter * (1.0 + 2.5 * _Vacuum + 0.4 * _Expansion);
                float cells = pow(0.5 + 0.5 * cos(6.2831853 * a / spacing), 6.0);
                float diamonds = _Diamonds * (1.0 - _Vacuum) * cells * exp(-a / (7.0 * spacing)) * exp(-d * d / (0.12 * sigma * sigma));
                // Turbulence in the tail: brightness rolls downstream.
                float roll = 0.8 + 0.4 * Noise1(a / (2.5 * sigma) - _Time.y * 9.0 + floor(_Time.y * 24.0) * 0.07);

                float3 coreColour = lerp(_CoreColor.rgb, _VacuumCoreColor.rgb, _Vacuum);
                // Two light sources, never a blend of their colours (S6 T10: interpolating the orange afterburning toward the vacuum
                // violet passed through salmon pink, and from 10–30 km up the whole plume read pink): the afterburning — the fuel-rich
                // exhaust burning in the air's oxygen, orange — dies away as the air thins; the faint blue-violet of the expanded jet's
                // own emission only grows where there is next to no air left. Between the two the plume is a dim orange haze about a
                // blue-white core.
                float air = 1.0 - _Vacuum;
                float3 burn = lerp(_EdgeColor.rgb, _TailColor.rgb, saturate(x * 1.6)) * (air * air * air) * 1.1;
                float3 thin = _VacuumEdgeColor.rgb * smoothstep(0.55, 1.0, _Vacuum) * 0.3;
                float3 glow = (burn + thin) * tail * across * roll;
                float3 hot = coreColour * (core * 1.6 + diamonds * 1.8);
                float3 radiance = (glow + hot) * (_Intensity * _Level * path * inside);

                float3 exposed = radiance * GetCurrentExposureMultiplier();
                // The camera's highlight: compressed softly toward the cap, keeping the hue — the core still reads brighter than the tail
                // (a hard clip flattened the whole jet into one cone of white), and the bloom sees a bright plume, not a sun.
                float peak = max(exposed.r, max(exposed.g, exposed.b));
                exposed *= peak > 1e-6 ? (_MaxExposed * peak / (_MaxExposed + peak)) / peak : 1.0;
                return float4(exposed, 1.0);
            }
            ENDHLSL
        }
    }
}
