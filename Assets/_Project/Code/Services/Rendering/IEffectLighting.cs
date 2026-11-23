using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// The light the scene's unlit effects are given (Sprint 6 T2), wrapped: smoke and steam scatter it (Spatium/FX/Smoke), the site's
    /// ground darkens and shines with the deluge's water. Shader globals, not pipeline state, so a port keeps it; all positions are
    /// scene positions relative to the floating origin, all light in lux or candela.
    /// </summary>
    public interface IEffectLighting
    {
        /// <summary>The Sun's light at the focus after the air (rgb lux on a surface square to it) and the sky's diffuse share (rgb lux).</summary>
        void SetAirLight(Vector3 sunLux, Vector3 skyLux);

        /// <summary>The brightest plume near the focus as a point source: where (scene), its luminous intensity (cd) and colour.</summary>
        void SetPlumeLight(Vector3 scenePosition, float candela, Color colour);

        /// <summary>The floodlights round the pad as one soft source: the pad's scene position and the illuminance there, lux.</summary>
        void SetSiteLight(Vector3 scenePosition, float lux);

        /// <summary>How wet the pad's surroundings are after an ignition's deluge, 0..1.</summary>
        void SetPadWetness(float wetness);
    }
}
