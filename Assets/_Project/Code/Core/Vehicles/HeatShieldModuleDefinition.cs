using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// An ablative heat shield (data for <c>Thermal.ThermalPhase</c>; M5 brief §E). The nose radius is not here: it comes from the
    /// part's aero data (<c>AeroEnd.ShieldNoseRadius</c>, one home).
    /// <list type="bullet">
    /// <item><see cref="MaxFlux"/> is the material's <b>qualified flux</b> (S5 T9, astrodynamics review A5): an ablator runs above the
    /// radiative-equilibrium flux of its surface limit (it is cooled by pyrolysis and blowing, not by re-radiation alone), so the limit is a
    /// tested datum of the material — Avcoat-class ≈ 10 MW/m² — applied to the total (convective + radiative) stagnation flux. Above it for
    /// longer than <see cref="OverLimitTolerance"/> the shield fails (spallation).</item>
    /// <item><see cref="MaxTemperature"/> and <see cref="Emissivity"/> give the surface temperature read-out only (radiative equilibrium,
    /// capped at the limit).</item>
    /// <item><see cref="AblationHeat"/> is the effective heat of ablation Q* (re-radiation and blowing included by definition, so the
    /// model uses the cold-wall flux): dm = <see cref="MeanToStagnation"/>·q̇_stag·A_wet·dt/Q*, A_wet =
    /// <see cref="WettedAreaFactor"/> × the base area, taken from the <see cref="Ablator"/> resource (a tank on the same part).
    /// At <see cref="MinimumAblator"/> or below the shield has burned through.</item>
    /// </list>
    /// </summary>
    public sealed class HeatShieldModuleDefinition : IPartModuleDefinition
    {
        /// <summary>The brief's ablator emissivity (0.85, (U)).</summary>
        public const double DefaultEmissivity = 0.85;

        /// <summary>The shield's mean flux over its wetted cap as a share of the stagnation flux (0.5, (U) ±0.15; M5 brief §E).</summary>
        public const double DefaultMeanToStagnation = 0.5;

        /// <summary>The wetted cap's area over the base area (1.04 for the Apollo-class cap, M5 brief §E).</summary>
        public const double DefaultWettedAreaFactor = 1.04;

        /// <summary>How long the stagnation flux may exceed the shield's limit before it fails, s (1 s, M5 brief §E).</summary>
        public const double DefaultOverLimitTolerance = 1.0;

        /// <summary>An Avcoat-class ablator's qualified stagnation flux, W/m² (≈ 10 MW/m²; S5 T9, astrodynamics review A5).</summary>
        public const double DefaultQualifiedFlux = 10e6;

        public HeatShieldModuleDefinition(ResourceId ablator, double maxTemperature, double ablationHeat, double emissivity = DefaultEmissivity,
            double meanToStagnation = DefaultMeanToStagnation, double wettedAreaFactor = DefaultWettedAreaFactor, double minimumAblator = 0,
            double overLimitTolerance = DefaultOverLimitTolerance, double qualifiedFlux = DefaultQualifiedFlux)
        {
            if (!(maxTemperature > 0) || !(ablationHeat > 0) || !(emissivity > 0 && emissivity <= 1) || !(meanToStagnation > 0) ||
                !(wettedAreaFactor > 0) || !(minimumAblator >= 0) || !(overLimitTolerance >= 0) || !(qualifiedFlux > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(maxTemperature), "Heat-shield data are positive (emissivity in (0, 1]).");
            }

            Ablator = ablator;
            MaxTemperature = maxTemperature;
            AblationHeat = ablationHeat;
            Emissivity = emissivity;
            MeanToStagnation = meanToStagnation;
            WettedAreaFactor = wettedAreaFactor;
            MinimumAblator = minimumAblator;
            OverLimitTolerance = overLimitTolerance;
            MaxFlux = qualifiedFlux;
        }

        /// <summary>The ablator resource (held in a tank module on the same part).</summary>
        public ResourceId Ablator { get; }

        /// <summary>Highest shield surface temperature (the read-out's cap), K.</summary>
        public double MaxTemperature { get; }

        /// <summary>Effective heat of ablation Q*: heat absorbed per kg of ablator lost, J/kg.</summary>
        public double AblationHeat { get; }

        /// <summary>Surface emissivity ε.</summary>
        public double Emissivity { get; }

        /// <summary>Mean flux over the wetted cap / stagnation flux.</summary>
        public double MeanToStagnation { get; }

        /// <summary>Wetted cap area / base area.</summary>
        public double WettedAreaFactor { get; }

        /// <summary>Ablator left at which the shield has burned through, kg.</summary>
        public double MinimumAblator { get; }

        /// <summary>How long the flux may exceed <see cref="MaxFlux"/> before the shield fails, s.</summary>
        public double OverLimitTolerance { get; }

        /// <summary>The material's qualified total stagnation flux, W/m².</summary>
        public double MaxFlux { get; }

        /// <summary>The surface temperature at stagnation flux <paramref name="flux"/>: min(T_max, (q̇/εσ)^¼), K.</summary>
        public double SurfaceTemperature(double flux) =>
            flux > 0 ? System.Math.Min(MaxTemperature, System.Math.Pow(flux / (Emissivity * Math.PhysicalConstants.StefanBoltzmann), 0.25)) : 0;

        public IPartModuleState CreateState() => new HeatShieldModuleState();
    }
}
