using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// <see cref="IEffectLighting"/> as shader globals (Spatium/FX/Smoke, Spatium/Terrain/Ground). HDR values go through
    /// <c>SetGlobalVector</c>, never <c>SetGlobalColor</c> (which would colour-space convert and clamp them).
    /// </summary>
    public sealed class ShaderEffectLighting : IEffectLighting
    {
        static readonly int AirSunId = Shader.PropertyToID("_SpatiumAirSun");
        static readonly int AirSkyId = Shader.PropertyToID("_SpatiumAirSky");
        static readonly int PlumeLightId = Shader.PropertyToID("_SpatiumPlumeLight");
        static readonly int PlumeColorId = Shader.PropertyToID("_SpatiumPlumeColor");
        static readonly int SiteLightId = Shader.PropertyToID("_SpatiumSiteLight");
        static readonly int PadWetnessId = Shader.PropertyToID("_SpatiumPadWetness");

        public void SetAirLight(Vector3 sunLux, Vector3 skyLux)
        {
            Shader.SetGlobalVector(AirSunId, sunLux);
            Shader.SetGlobalVector(AirSkyId, skyLux);
        }

        public void SetPlumeLight(Vector3 scenePosition, float candela, Color colour)
        {
            Shader.SetGlobalVector(PlumeLightId, new Vector4(scenePosition.x, scenePosition.y, scenePosition.z, candela));
            // The colour a light of it shines with (a light's colour is sRGB and linearised), as a vector: no clamping.
            Color linear = colour.linear;
            Shader.SetGlobalVector(PlumeColorId, new Vector4(linear.r, linear.g, linear.b, 1f));
        }

        public void SetSiteLight(Vector3 scenePosition, float lux)
        {
            Shader.SetGlobalVector(SiteLightId, new Vector4(scenePosition.x, scenePosition.y, scenePosition.z, lux));
        }

        public void SetPadWetness(float wetness)
        {
            Shader.SetGlobalVector(PadWetnessId, new Vector4(wetness, 0f, 0f, 0f));
        }
    }
}
