// The site's small lamps at night (S6 T10): red obstruction lights on the towers and masts, sodium road lamps, a facility's lit doors and
// windows — each a point source of a stated luminous intensity, drawn as a camera-facing quad whose Gaussian spot is the lamp's light
// spread over at least a pixel or two (never sub-pixel shimmer): the illuminance at the eye, I/d², over the spot's solid angle gives the
// radiance, so a lamp is exactly as bright as its candela at any distance and the camera's exposure decides how it reads. Additive,
// pre-exposed, the brightest compressed softly toward a cap (as the plume's) so bloom sees a bright point, not a sun.
// Mesh: four vertices per lamp at its centre (site frame), uv0 = the quad's corner (±1), uv1 = (candela, the lamp's size in metres,
// flash period s (0 steady), flash phase), colour = its linear colour. _Level (set by SiteLampsView) turns them on at dusk.
Shader "Spatium/FX/Lamp"
{
    Properties
    {
        _Level("Level (0 off … 1 on)", Range(0, 1)) = 0
        _MinPixels("Smallest spot, pixels (σ)", Float) = 1.1
        _MaxExposed("Exposed value cap (pre-tonemap)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+45" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One One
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

            CBUFFER_START(UnityPerMaterial)
            float _Level;
            float _MinPixels;
            float _MaxExposed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float2 corner : TEXCOORD0;
                float4 lamp : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                nointerpolation float3 radiance : TEXCOORD1;   // the spot's peak radiance, pre-exposure (nits)
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 centre = TransformObjectToWorld(input.positionOS);
                float distance = max(length(centre), 0.1);
                float3 forward = centre / distance;
                float3 right = normalize(cross(forward, abs(forward.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 up = cross(right, forward);

                // The spot's angular σ: the lamp's own size, or a pixel or so, whichever is larger.
                float pixel = 2.0 / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1]));
                float sigma = max(0.5 * input.lamp.y / distance, _MinPixels * pixel);
                float halfAngle = 3.0 * sigma;
                float3 position = centre + (right * input.corner.x + up * input.corner.y) * (halfAngle * distance);

                float flash = input.lamp.z > 0.0 ? step(frac(_Time.y / input.lamp.z + input.lamp.w), 0.35) : 1.0;
                // Illuminance at the eye over the spot's solid angle (a 2-D Gaussian: 2πσ²) is its peak radiance.
                float illuminance = input.lamp.x / (distance * distance);
                output.radiance = input.color.rgb * illuminance / (TWO_PI * sigma * sigma) * flash * _Level;
                output.positionCS = TransformWorldToHClip(position);
                output.corner = input.corner * 3.0;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float r2 = dot(input.corner, input.corner);
                float3 exposed = input.radiance * exp(-0.5 * r2) * GetCurrentExposureMultiplier();
                float peak = max(exposed.r, max(exposed.g, exposed.b));
                exposed *= peak > 1e-6 ? (_MaxExposed * peak / (_MaxExposed + peak)) / peak : 1.0;
                return float4(exposed, 1.0);
            }
            ENDHLSL
        }
    }
}
