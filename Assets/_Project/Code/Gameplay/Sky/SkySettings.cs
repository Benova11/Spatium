using UnityEngine;

namespace Spatium.Gameplay.Sky
{
    /// <summary>Tunables of the sky presenter (one home per number, rules §9): the camera operator's exposure and the cloud layer.</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Sky", fileName = "SkySettings")]
    public sealed class SkySettings : ScriptableObject
    {
        [Header("Exposure (EV100)")]
        [Tooltip("Exposure when the focus is in sunlight, EV100.")]
        [SerializeField] double _sunlitExposure = 14.6;
        [Tooltip("Exposure in the planet's shadow, EV100.")]
        [SerializeField] double _shadowExposure = 5.5;
        [Tooltip("Half-width of the twilight band around the shadow edge, measured as the sun-ray's clearance above the surface, m.")]
        [SerializeField] double _twilightDepth = 60000.0;
        [Tooltip("Time constant of the exposure's adaptation, s (real time).")]
        [SerializeField] double _adaptationSeconds = 1.5;

        [Tooltip("Below this altitude over an airless body the airless-ground bias is applied (fading in from it), m.")]
        [SerializeField] double _airlessSurfaceCeiling = 20000.0;
        [Tooltip("Exposure added on airless ground, EV: regolith reflects about as brightly at any Sun elevation when seen at a low " +
                 "angle (Lommel–Seeliger), so the operator does not open up for a low Sun; this only opens up for its dark albedo " +
                 "(mare ≈ 0.07, a third of a grey card's) as a photographer on the surface would, short of clipping the white lander.")]
        [SerializeField] double _airlessSurfaceBias = 1.0;

        [Header("Shadows")]
        [Tooltip("How far the Sun's shadows reach per metre of altitude, m (the quality tier's distance is the least).")]
        [SerializeField] double _shadowRangePerAltitude = 2.5;
        [Tooltip("The farthest the Sun's shadows reach, m.")]
        [SerializeField] double _maxShadowRange = 500000.0;

        [Header("Clouds")]
        [Tooltip("Altitude where the volumetric cloud layer starts to fade out, m.")]
        [SerializeField] double _cloudFadeStart = 18000.0;
        [Tooltip("Altitude where the volumetric cloud layer is gone (the planet shader's clouds carry the view), m.")]
        [SerializeField] double _cloudFadeEnd = 45000.0;
        [Tooltip("Simulation time for the cloud layer to drift once around the planet, s.")]
        [SerializeField] double _cloudDriftPeriod = 14.0 * 86400.0;

        [Header("Ground detail")]
        [Tooltip("Tile size the ground-detail offset wraps at, m (the detail texture's period).")]
        [SerializeField] double _detailWrap = 1024.0;

        public double SunlitExposure => _sunlitExposure;
        public double ShadowExposure => _shadowExposure;
        public double TwilightDepth => _twilightDepth;
        public double AdaptationSeconds => _adaptationSeconds;
        public double AirlessSurfaceCeiling => _airlessSurfaceCeiling;
        public double AirlessSurfaceBias => _airlessSurfaceBias;
        public double ShadowRangePerAltitude => _shadowRangePerAltitude;
        public double MaxShadowRange => _maxShadowRange;
        public double CloudFadeStart => _cloudFadeStart;
        public double CloudFadeEnd => _cloudFadeEnd;
        public double CloudDriftPeriod => _cloudDriftPeriod;
        public double DetailWrap => _detailWrap;
    }
}
