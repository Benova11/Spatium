using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// The sea's tunables, one home (rules §9): the sea state (a wind sea on the Pierson–Moskowitz spectrum and one swell), the near
    /// ocean surface's reach and fade-in with descent, the floating capsule's draft and how it rides the swell, and the splash. Written by
    /// the content builder; the sea state is the same everywhere on Earth for now (a weather model is later work).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Ocean", fileName = "OceanSettings")]
    public sealed class OceanSettings : ScriptableObject
    {
        [Header("Sea state")]
        [Tooltip("Wind speed 10 m up, m/s (7.5 m/s: sea state 4, significant wave height ≈ 1.2 m).")]
        [SerializeField] float _windSpeed = 7.5f;
        [Tooltip("The direction the wind sea travels, degrees from east toward north.")]
        [SerializeField] float _windDirection = 35f;
        [Tooltip("How far the wind waves spread either side of the wind, degrees.")]
        [SerializeField] float _spread = 55f;
        [Tooltip("Swell: wavelength (m), amplitude (m) and direction (degrees from east toward north).")]
        [SerializeField] float _swellWavelength = 140f;
        [SerializeField] float _swellAmplitude = 0.55f;
        [SerializeField] float _swellDirection = 70f;
        [Tooltip("Waves in the sum (≤ 16, the shaders' arrays); the vertex stage moves the longest of them.")]
        [SerializeField] int _waveCount = 16;
        [SerializeField] int _vertexWaves = 10;
        [Tooltip("Sharpness of the crests (Gerstner Q summed over the waves, 0 round … 1 cusped).")]
        [SerializeField] float _steepness = 0.62f;
        [Tooltip("Slope of the capillary ripples drawn in the shader.")]
        [SerializeField] float _capillarySlope = 0.065f;
        [Tooltip("The pattern's tile, m: every wave is a whole number of cycles across it, so the body-fixed coordinates wrap seamlessly.")]
        [SerializeField] float _tilePeriod = 8192f;
        [Tooltip("Seed of the waves' directions and phases.")]
        [SerializeField] int _seed = 7;

        [Tooltip("The waves' body-fixed anchor is re-chosen under the focus beyond this distance from it, m (the pattern carries over).")]
        [SerializeField] float _reanchorDistance = 400000f;
        [Tooltip("The sky planet's far ocean carries the waves below this altitude, m, fading in over the next metres down.")]
        [SerializeField] float _farOceanTop = 150000f;
        [SerializeField] float _farOceanFade = 60000f;

        [Header("The near surface")]
        [Tooltip("Below this altitude over water the ocean surface starts to fade in, m (the sky planet's sea — the same waves — carries the " +
                 "view above). Under the cloud deck's base (S6 T10): the surface is a transparent, drawn after the volumetric clouds, and from " +
                 "above the deck it covered every cloud between the camera and the sea.")]
        [SerializeField] float _fadeInTop = 1700f;
        [Tooltip("At and below this altitude it is fully drawn, m.")]
        [SerializeField] float _fadeInBottom = 1100f;
        [Tooltip("The mesh reaches past the horizon by this factor (its rim is never seen).")]
        [SerializeField] float _horizonMargin = 1.25f;
        [Tooltip("The mesh's reach is at least this, m.")]
        [SerializeField] float _minimumReach = 30000f;
        [Tooltip("Sea within this many metres of the focus's nadir counts as 'over water' (the land/sea mask's cell is ~5 km).")]
        [SerializeField] float _waterSearchRadius = 20000f;

        [Header("Floating")]
        [Tooltip("How deep the capsule's lowest point sits below the mean surface once afloat, m (Core seats it on the surface; the " +
                 "draft is presentation: a 9 t, 2.5 m capsule floats with its shield under water).")]
        [SerializeField] float _draft = 0.9f;
        [Tooltip("Waves shorter than this multiple of the vehicle's diameter lift it as a whole only partly (it averages them).")]
        [SerializeField] float _bobFilter = 3f;
        [Tooltip("How much of the surface's slope the capsule follows (it is stiff in roll and pitch; 1 = rides it exactly).")]
        [SerializeField] float _tiltFollow = 0.55f;

        [Header("Splash")]
        [Tooltip("Sink speed at which the splash is at its reference size, m/s.")]
        [SerializeField] float _splashReferenceSpeed = 9f;
        [Tooltip("Mass at which the splash is at its reference size, kg (it grows with the cube root of mass).")]
        [SerializeField] float _splashReferenceMass = 9000f;
        [Tooltip("Foam's albedo (sunlit foam and spray radiance = albedo × sunlight / π).")]
        [SerializeField] float _foamAlbedo = 0.7f;
        [Tooltip("How long the foam ring and wake last, s.")]
        [SerializeField] float _foamLife = 45f;

        public float WindSpeed => _windSpeed;
        public float WindDirection => _windDirection;
        public float Spread => _spread;
        public float SwellWavelength => _swellWavelength;
        public float SwellAmplitude => _swellAmplitude;
        public float SwellDirection => _swellDirection;
        public int WaveCount => Mathf.Clamp(_waveCount, 1, OceanWaves.MaxWaves);
        public int VertexWaves => Mathf.Clamp(_vertexWaves, 0, WaveCount);
        public float Steepness => _steepness;
        public float CapillarySlope => _capillarySlope;
        public float TilePeriod => _tilePeriod;
        public int Seed => _seed;
        public float ReanchorDistance => _reanchorDistance;
        public float FarOceanTop => _farOceanTop;
        public float FarOceanFade => _farOceanFade;
        public float FadeInTop => _fadeInTop;
        public float FadeInBottom => _fadeInBottom;
        public float HorizonMargin => _horizonMargin;
        public float MinimumReach => _minimumReach;
        public float WaterSearchRadius => _waterSearchRadius;
        public float Draft => _draft;
        public float BobFilter => _bobFilter;
        public float TiltFollow => _tiltFollow;
        public float SplashReferenceSpeed => _splashReferenceSpeed;
        public float SplashReferenceMass => _splashReferenceMass;
        public float FoamAlbedo => _foamAlbedo;
        public float FoamLife => _foamLife;
    }
}
