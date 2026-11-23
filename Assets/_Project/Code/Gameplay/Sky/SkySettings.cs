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
        [Tooltip("Exposure in an atmosphere's night low over the ground, EV100: dark-adapted like the airless night (the sky's stars, " +
                 "moonlight on cloud and sea, a lit capsule read; nothing is lit that is not). The planet's-shadow exposure above holds from " +
                 "orbit; this one takes over on the way down.")]
        [SerializeField] double _nightLowExposure = -3.5;
        [Tooltip("Altitude below which the low-night exposure is fully in force, m (it blends to the shadow exposure by twice it).")]
        [SerializeField] double _nightLowAltitude = 30000.0;
        [Tooltip("Half-width of the twilight band around the shadow edge, measured as the sun-ray's clearance above the surface, m.")]
        [SerializeField] double _twilightDepth = 60000.0;
        [Tooltip("Time constant of the exposure's adaptation, s (real time).")]
        [SerializeField] double _adaptationSeconds = 1.5;

        [Header("Airless daylight (metered for the sunlit ground)")]
        [Tooltip("The Sun's illuminance at 1 AU above any atmosphere, lux (the scene's Sun light is given this).")]
        [SerializeField] double _sunIlluminance = 128000.0;
        [Tooltip("Normal albedo of the ground the operator meters on, and that lights the shadows (mare regolith).")]
        [SerializeField] double _airlessGroundReflectance = 0.1;
        [Tooltip("Cosine of the typical viewing angle onto the ground in the lunar-Lambert gain 2μ0/(μ0 + μ) of the metered ground.")]
        [SerializeField] double _airlessMeterViewCosine = 0.3;
        [Tooltip("The smallest Sun incidence (cosine) the meter opens up for (at the terminator).")]
        [SerializeField] double _airlessMeterMinimumIncidence = 0.02;
        [Tooltip("The pre-tonemap value the metered ground is exposed to (about 45 % display grey after the tonemapper).")]
        [SerializeField] double _airlessMeterTarget = 0.30;
        [Tooltip("The fraction of a shaded vertical face's view that sunlit ground fills on the surface (aloft it shrinks with the disc).")]
        [SerializeField] double _groundBounceViewFraction = 0.5;
        [Tooltip("Exposure (EV) in an airless body's shadow: dark-adapted, the ground under earthshine near black and the stars out "
                 + "(no sky glow hides them).")]
        [SerializeField] double _airlessShadowExposure = -1.5;
        [Tooltip("Normal albedo of the brightest ground the camera may see squarely sunlit (a highland slope facing the Sun near the "
                 + "terminator): the meter never opens up so far that it clips.")]
        [SerializeField] double _airlessHighlightReflectance = 0.16;
        [Tooltip("The pre-tonemap value that brightest sun-facing ground is held at (below the tonemapper's white: lit peaks keep detail).")]
        [SerializeField] double _airlessHighlightTarget = 0.9;
        [Tooltip("Once the Sun has set under the focus, over this cosine of its depression the airless meter blends from the " +
                 "ground to plain sunlight exposure (a lit vehicle over the dark side).")]
        [SerializeField] double _airlessMeterTerminatorWidth = 0.05;
        [Tooltip("The steepest slopes of the airless ground, degrees: with the Sun below 10° the highlight floor meters the brightest slope as one this steep turned to the Sun.")]
        [SerializeField] double _airlessSteepestSlope = 30.0;

        [Header("Shadows")]
        [Tooltip("How far the Sun's shadows reach per metre of altitude, m (the quality tier's distance is the least).")]
        [SerializeField] double _shadowRangePerAltitude = 2.5;
        [Tooltip("The first shadow cascade ends this far from the camera, m (it holds the vehicle close up).")]
        [SerializeField] double _firstShadowCascade = 60.0;
        [Tooltip("The second shadow cascade ends this far from the camera, m (the vehicle and its shadow at a distance).")]
        [SerializeField] double _secondShadowCascade = 400.0;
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
        public double NightLowExposure => _nightLowExposure;
        public double NightLowAltitude => _nightLowAltitude;
        public double TwilightDepth => _twilightDepth;
        public double AdaptationSeconds => _adaptationSeconds;
        public double SunIlluminance => _sunIlluminance;
        public double AirlessGroundReflectance => _airlessGroundReflectance;
        public double AirlessMeterViewCosine => _airlessMeterViewCosine;
        public double AirlessMeterMinimumIncidence => _airlessMeterMinimumIncidence;
        public double AirlessMeterTarget => _airlessMeterTarget;
        public double GroundBounceViewFraction => _groundBounceViewFraction;
        public double AirlessShadowExposure => _airlessShadowExposure;
        public double AirlessMeterTerminatorWidth => _airlessMeterTerminatorWidth;
        public double AirlessSteepestSlope => _airlessSteepestSlope;
        public double AirlessHighlightReflectance => _airlessHighlightReflectance;
        public double AirlessHighlightTarget => _airlessHighlightTarget;
        public double ShadowRangePerAltitude => _shadowRangePerAltitude;
        public double MaxShadowRange => _maxShadowRange;
        public double FirstShadowCascade => _firstShadowCascade;
        public double SecondShadowCascade => _secondShadowCascade;
        public double CloudFadeStart => _cloudFadeStart;
        public double CloudFadeEnd => _cloudFadeEnd;
        public double CloudDriftPeriod => _cloudDriftPeriod;
        public double DetailWrap => _detailWrap;
    }
}
