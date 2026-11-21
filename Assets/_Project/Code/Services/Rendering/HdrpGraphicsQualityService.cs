using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// HDRP adapter for <see cref="IGraphicsQualityService"/>: writes a tier's shadow resolution on the sun, its shadow distance
    /// on the sky volume's live (private) profile, and tells the sky adapter whether volumetric clouds may draw. Passive scene
    /// object; applied from the session's start list.
    /// </summary>
    public sealed class HdrpGraphicsQualityService : MonoBehaviour, IGraphicsQualityService
    {
        [SerializeField] Volume _volume;
        [SerializeField] Light _sun;
        [SerializeField] HdrpSkyRenderer _sky;

        public void Apply(GraphicsQualityTier tier)
        {
            HDAdditionalLightData sun = _sun.GetComponent<HDAdditionalLightData>();
            sun.SetShadowResolutionOverride(true);
            sun.SetShadowResolution(tier.SunShadowResolution);

            // Volume.profile is the private copy the sky adapter made (and destroys with the scene); the shared asset is untouched.
            VolumeProfile profile = _volume.profile;
            if (!profile.TryGet(out HDShadowSettings shadows))
            {
                shadows = profile.Add<HDShadowSettings>();
            }

            // The sky adapter is the one writer of the shadow distance (it follows altitude); the tier sets its floor.
            _sky.SetShadowFloor(tier.MaxShadowDistance);
            _sky.SetVolumetricCloudsAllowed(tier.VolumetricClouds);
        }
    }
}
