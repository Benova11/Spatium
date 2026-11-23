using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The entry plasma's tunables, one home (rules §9; return UX §9, §11.4–11.5): how the shock layer, the wake and the ablation sparks
    /// follow Core's stagnation heat flux, the air density and the ablation rate; incandescence of hot parts; the light the plasma casts
    /// on the capsule and into the cockpit; the exposure a camera holds so the glow does not clip. Written by the content builder.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Entry Effects", fileName = "EntryEffectsSettings")]
    public sealed class EntryEffectsSettings : ScriptableObject
    {
        [Header("When it glows (stagnation flux, W/m²)")]
        [Tooltip("Below this stagnation flux nothing glows (a few W/cm²: the first faint glow near 90 km on a lunar return).")]
        [SerializeField] float _fluxOnset = 2.0e4f;
        [Tooltip("The flux at which the shock layer reaches its reference luminance (a lunar return peaks near 4–5 MW/m²).")]
        [SerializeField] float _fluxReference = 4.0e6f;

        [Header("Shock layer (the bow glow on the shield side)")]
        [Tooltip("The shock layer's luminance at the reference flux, nits. It scales with the flux (radiance rises with the energy " +
                 "the flow dumps per second).")]
        [SerializeField] float _shockLuminance = 2.5e5f;
        [Tooltip("Colour at high density (equilibrium air and ablation products, sodium and carbon: orange-white), linear.")]
        [SerializeField] Color _shockDense = new Color(1.0f, 0.62f, 0.30f);
        [Tooltip("Colour at low density (non-equilibrium N₂⁺ and O lines high in the air: violet-pink), linear.")]
        [SerializeField] Color _shockThin = new Color(0.78f, 0.45f, 1.0f);
        [Tooltip("Air density at which the colour is halfway from thin to dense, kg/m³ (≈ 70 km).")]
        [SerializeField] float _colourDensity = 8.0e-5f;
        [Tooltip("The hot core near the stagnation point, a multiple of the shock colour toward white (0 none).")]
        [SerializeField] float _shockCoreWhite = 0.55f;

        [Header("Wake (the trail behind the capsule)")]
        [Tooltip("The wake's luminance next to the capsule, a fraction of the shock layer's.")]
        [SerializeField] float _wakeFraction = 0.22f;
        [Tooltip("The wake's length per metre per second of air speed, s (how long the gas stays luminous).")]
        [SerializeField] float _wakeSeconds = 0.035f;
        [Tooltip("The wake never grows beyond this, m, nor shrinks below the capsule's size.")]
        [SerializeField] float _wakeMaxLength = 420f;
        [Tooltip("Colour of the wake (ablation products cool through orange to red), linear.")]
        [SerializeField] Color _wakeColour = new Color(1.0f, 0.45f, 0.16f);
        [Tooltip("In thin air the wake is longer and more diffuse: its length × (1 + this) at zero density.")]
        [SerializeField] float _wakeThinStretch = 1.2f;

        [Header("Ablation sparks")]
        [Tooltip("Sparks emitted per second per kilogram per second of ablator burned.")]
        [SerializeField] float _sparksPerKilogram = 220f;
        [Tooltip("The most sparks per second.")]
        [SerializeField] float _maxSparkRate = 600f;
        [Tooltip("A spark's luminance, nits (an incandescent char fleck near 2,500 K).")]
        [SerializeField] float _sparkLuminance = 6.0e4f;
        [Tooltip("How fast the sparks stream away downstream (relative to the capsule), m/s.")]
        [SerializeField] float _sparkSpeed = 260f;
        [Tooltip("Smoothing of the ablation rate between simulation steps, s.")]
        [SerializeField] float _ablationSmoothing = 0.5f;

        [Header("Incandescence of hot parts")]
        [Tooltip("Hemispherical emissivity of a hot surface (the colour is the blackbody's at its temperature).")]
        [SerializeField] float _emissivity = 0.85f;
        [Tooltip("Below this temperature a part does not glow visibly, K (Draper point ≈ 800 K).")]
        [SerializeField] float _glowOnset = 760f;

        [Header("Light from the plasma")]
        [Tooltip("The plasma's light on the capsule's own surfaces: the point light's flux per nit of shock luminance, lm (π·L·A " +
                 "for a glowing shell of area A ≈ 20 m², softened: the shell is not opaque).")]
        [SerializeField] float _lightLumensPerNit = 25f;
        [Tooltip("The light into the cockpit through the windows: lumens per nit of the wake luminance beside the capsule (the windows " +
                 "look at the flow round the shoulder, not at the stagnation point).")]
        [SerializeField] float _cockpitLumensPerNit = 1.2f;
        [Tooltip("The cockpit light's flicker depth (0..1); its frequencies stay at or under 2 Hz; none with reduce motion.")]
        [SerializeField] float _cockpitFlicker = 0.18f;

        [Header("Camera exposure")]
        [Tooltip("While the plasma glows the camera stops down so the shock layer sits at this pre-tonemap value (bright, not clipped).")]
        [SerializeField] float _exposureTarget = 3.0f;

        public float FluxOnset => _fluxOnset;
        public float FluxReference => _fluxReference;
        public float ShockLuminance => _shockLuminance;
        public Color ShockDense => _shockDense;
        public Color ShockThin => _shockThin;
        public float ColourDensity => _colourDensity;
        public float ShockCoreWhite => _shockCoreWhite;
        public float WakeFraction => _wakeFraction;
        public float WakeSeconds => _wakeSeconds;
        public float WakeMaxLength => _wakeMaxLength;
        public Color WakeColour => _wakeColour;
        public float WakeThinStretch => _wakeThinStretch;
        public float SparksPerKilogram => _sparksPerKilogram;
        public float MaxSparkRate => _maxSparkRate;
        public float SparkLuminance => _sparkLuminance;
        public float SparkSpeed => _sparkSpeed;
        public float AblationSmoothing => _ablationSmoothing;
        public float Emissivity => _emissivity;
        public float GlowOnset => _glowOnset;
        public float LightLumensPerNit => _lightLumensPerNit;
        public float CockpitLumensPerNit => _cockpitLumensPerNit;
        public float CockpitFlicker => _cockpitFlicker;
        public float ExposureTarget => _exposureTarget;
    }
}
