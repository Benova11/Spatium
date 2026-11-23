using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The exhaust column's tunables, one home (rules §9; S6 T10): the climbing vehicle's cooled exhaust and condensation left in the air
    /// as one continuous column — where it starts forming, how densely it is sampled, how wide and thick it is born, how it spreads,
    /// shears in the wind and fades. Written by the content builder (<c>ExhaustColumnContent</c>).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Exhaust Column", fileName = "ExhaustColumnSettings")]
    public sealed class ExhaustColumnSettings : ScriptableObject
    {
        [Header("Recording")]
        [Tooltip("Points the column holds (a session's whole ascent through the air; the oldest go first when full).")]
        [SerializeField] int _capacity = 2048;
        [Tooltip("The column forms this far down the exhaust from the nozzles, m (the hot plume above it is transparent).")]
        [SerializeField] float _formDistance = 30f;
        [Tooltip("It starts once the nozzles are this high over the ground, m (below, the launch cloud's own column carries it).")]
        [SerializeField] float _startHeight = 120f;
        [Tooltip("It forms only where the air's pressure is above this fraction of sea level's (about 85 km up).")]
        [SerializeField] float _minimumPressure = 3e-6f;
        [Tooltip("Spacing of its points: this share of the altitude, clamped between the two, m.")]
        [SerializeField] float _spacingPerAltitude = 0.004f;
        [SerializeField] float _minimumSpacing = 8f;
        [SerializeField] float _maximumSpacing = 250f;

        [Header("Shape")]
        [Tooltip("Its Gaussian radius σ where it forms for one engine at full thrust, m; it grows with the engines' summed level to this power.")]
        [SerializeField] float _initialSigma = 5f;
        [SerializeField] float _sigmaLevelPower = 0.4f;
        [Tooltip("Spread: σ grows by a·√age + b·age (m, s), the first term growing further in thin air (×(1 + altitude / c)).")]
        [SerializeField] Vector3 _spread = new Vector3(1.6f, 0.06f, 12000f);
        [Tooltip("Its optical thickness side on where it forms, for one engine at full thrust and the reference speed (it thins as the vehicle " +
                 "speeds up: the same exhaust spread along more metres).")]
        [SerializeField] float _opacity = 2.4f;
        [SerializeField] float _referenceSpeed = 250f;
        [Tooltip("Above this altitude the exhaust is mostly vapour that does not condense: thickness falls by e over the next scale, m.")]
        [SerializeField] Vector2 _thinAbove = new Vector2(30000f, 18000f);
        [Tooltip("How long it takes to fade away, s (e-folding).")]
        [SerializeField] float _life = 1500f;

        [Header("Wind (shear)")]
        [Tooltip("The wind at the ground, at the jet stream and high up: x east, y north, m/s; z the altitude of the knot, m.")]
        [SerializeField] Vector3 _windLow = new Vector3(-2.2f, 1.4f, 0f);
        [SerializeField] Vector3 _windJet = new Vector3(28f, 9f, 11500f);
        [SerializeField] Vector3 _windHigh = new Vector3(-12f, 4f, 40000f);

        [Header("Look")]
        [Tooltip("The column's single-scattering albedo (water droplets and ice: nearly white).")]
        [SerializeField] float _albedo = 0.92f;

        public int Capacity => Mathf.Max(16, _capacity);
        public float FormDistance => _formDistance;
        public float StartHeight => _startHeight;
        public float MinimumPressure => _minimumPressure;
        public float SpacingPerAltitude => _spacingPerAltitude;
        public float MinimumSpacing => _minimumSpacing;
        public float MaximumSpacing => _maximumSpacing;
        public float InitialSigma => _initialSigma;
        public float SigmaLevelPower => _sigmaLevelPower;
        public Vector3 Spread => _spread;
        public float Opacity => _opacity;
        public float ReferenceSpeed => _referenceSpeed;
        public Vector2 ThinAbove => _thinAbove;
        public float Life => _life;
        public Vector3 WindLow => _windLow;
        public Vector3 WindJet => _windJet;
        public Vector3 WindHigh => _windHigh;
        public float Albedo => _albedo;
    }
}
