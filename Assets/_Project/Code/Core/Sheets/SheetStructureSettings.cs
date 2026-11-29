using System;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The one home of the sheet's structural sizing rule and its margin (immutable, SI; S7 T4). A part of a sheet's stack — the payload
    /// carrier, fairing, payload adapter, a tank, a thrust structure, an interstage, a transition — carries at its lower joint the mass
    /// M above that joint (itself and its propellant included, as loaded), in two cases:
    /// <list type="bullet">
    /// <item><b>Peak acceleration</b> (a burn's end, out of the air, engines centred): N_A = min(M·a_peak, T) — the ascent program's
    /// acceleration limit <see cref="PeakAcceleration"/>, never more than the largest thrust T of a stage at or below the part (a thrust
    /// cannot press harder than itself).</item>
    /// <item><b>Max q</b>: N_B = min(M·a_q, T) + q·C_D·S — <see cref="MaxQAcceleration"/>, plus the drag at
    /// <see cref="MaxDynamicPressure"/> on the largest cross-section S at or above the part (<see cref="DragCoefficient"/>) — with the
    /// bending of the trimmed vehicle at <see cref="AngleOfAttack"/>: the nose's slender-body normal force F = q·α·C_Nα·S_n
    /// (<see cref="NoseNormalForceSlope"/> on the nose's base area S_n, taken at the nose tip z_n), the engines' side force
    /// G = F·(z_n − z_C)/(z_C − z_b) that holds the attitude about the vehicle's centre z_C from the base z_b, the vehicle's lateral
    /// acceleration a_l = (F + G)/M_v, and at the joint z_j the moment B = |F·(z_n − z_j) − a_l·M·(z_M − z_j)| (z_M the carried
    /// mass's centre: its inertia relieves the nose's load; the vehicle's totals are taken on the stock parts' masses).</item>
    /// </list>
    /// The equivalent axial load is N_eq = max(N_A, N_B + 2B/r), r the narrower joint's radius (the equivalent load of
    /// <c>StructuralLimitRules</c>), and the part's <b>design compression</b> N_d = <see cref="Margin"/> × (N_eq − P), P its own
    /// pressure preload (a tank's wall carries its pressure in tension — the structural model's own relief; never under
    /// <see cref="MinimumLoadShare"/> of N_eq); <see cref="Margin"/> is <see cref="SizingMargin"/>, the one the content builders
    /// size the catalogue's parts with. The wall is the one that buckles at N_d. The dry mass follows the wall: m = m_stock + μ·(t − t_stock),
    /// μ = min(<see cref="FittingsFactor"/> × <see cref="WallDensity"/> × shell area, m_stock / t_stock) — the metal a wall gains or
    /// sheds with its frames and fittings, but never more per millimetre than the stock part's own mass per millimetre of its wall (a
    /// stock shell lighter than its smeared wall is not solid metal).
    /// </summary>
    public sealed class SheetStructureSettings
    {
        /// <summary>The acceleration at max q the rule is stated at: 2.5 g (no design of the parts lifts off above 2.2, and the program throttles through max q).</summary>
        public const double DefaultMaxQAcceleration = 2.5 * PhysicalConstants.StandardGravity;

        /// <summary>
        /// The one sizing margin (its home; gate-4 S2): a part's design compression (failure) over its sizing load. It is the ultimate
        /// factor (<c>StructuralLimitRules.UltimateFactor</c>, 1.4: failure over design limit) times ≈ 1.07 of headroom, so a part's
        /// design limit sits ≈ 7 % above the load it was sized for — the nominal ascent and the design case stay just under the HUD's
        /// design-limit caution, and failure is 1.5 × away. The sheet's rule (<see cref="For"/>) and the content builders that size
        /// the catalogue's parts (<c>VehicleContentBuilder.SizingMargin</c>, the lunar parts with it) both read it here.
        /// </summary>
        public const double SizingMargin = 1.5;

        public SheetStructureSettings(double peakAcceleration, double maxQAcceleration, double maxDynamicPressure, double angleOfAttack, double noseNormalForceSlope,
            double dragCoefficient, double margin, double minimumLoadShare, double wallDensity, double fittingsFactor)
        {
            if (!(peakAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(peakAcceleration));
            if (!(maxQAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxQAcceleration));
            if (!(maxDynamicPressure >= 0)) throw new ArgumentOutOfRangeException(nameof(maxDynamicPressure));
            if (!(margin >= 1)) throw new ArgumentOutOfRangeException(nameof(margin), "A sizing margin is 1 or more.");
            if (!(minimumLoadShare > 0) || minimumLoadShare > 1) throw new ArgumentOutOfRangeException(nameof(minimumLoadShare));
            if (!(wallDensity > 0)) throw new ArgumentOutOfRangeException(nameof(wallDensity));
            if (!(fittingsFactor >= 1)) throw new ArgumentOutOfRangeException(nameof(fittingsFactor));
            PeakAcceleration = peakAcceleration;
            MaxQAcceleration = maxQAcceleration;
            MaxDynamicPressure = maxDynamicPressure;
            AngleOfAttack = angleOfAttack;
            NoseNormalForceSlope = noseNormalForceSlope;
            DragCoefficient = dragCoefficient;
            Margin = margin;
            MinimumLoadShare = minimumLoadShare;
            WallDensity = wallDensity;
            FittingsFactor = fittingsFactor;
        }

        /// <summary>
        /// The rule for a program that holds <paramref name="peakAcceleration"/> m/s² and flies through at most
        /// <paramref name="maxDynamicPressure"/> Pa (the ascent program's limit and the trim's highest max-Q setting: their homes are
        /// there): <see cref="DefaultMaxQAcceleration"/> and 3° at max q, slender-body slope 2, drag coefficient 0.5, <see cref="SizingMargin"/>, at
        /// least a tenth of the load whatever a tank's pressure relieves, aluminium-lithium 2,700 kg/m³, 30 % for frames and fittings.
        /// </summary>
        public static SheetStructureSettings For(double peakAcceleration, double maxDynamicPressure) => new SheetStructureSettings(
            peakAcceleration, DefaultMaxQAcceleration, maxDynamicPressure, 3.0 * MathD.DegreesToRadians, AeroCoefficients.SlenderBodyNormalForceSlope, 0.5, SizingMargin,
            0.1, 2700.0, 1.3);

        /// <summary>The sensed acceleration the ascent program holds a burn under, m/s².</summary>
        public double PeakAcceleration { get; }

        /// <summary>The sensed acceleration at max q, m/s².</summary>
        public double MaxQAcceleration { get; }

        /// <summary>The highest dynamic pressure a program flies the design through, Pa.</summary>
        public double MaxDynamicPressure { get; }

        /// <summary>The angle of attack the structure is sized for at max q, rad.</summary>
        public double AngleOfAttack { get; }

        /// <summary>The nose's normal-force slope on its base area, per radian.</summary>
        public double NoseNormalForceSlope { get; }

        /// <summary>The stack's drag coefficient at max q on its largest cross-section.</summary>
        public double DragCoefficient { get; }

        /// <summary>Design (failure) compression over the equivalent axial load.</summary>
        public double Margin { get; }

        /// <summary>A wall is sized for at least this share of its equivalent load, whatever its pressure relieves.</summary>
        public double MinimumLoadShare { get; }

        /// <summary>The wall material's density, kg/m³.</summary>
        public double WallDensity { get; }

        /// <summary>Shell mass with its frames, stringer ends, rings and separation fittings over the bare smeared wall's.</summary>
        public double FittingsFactor { get; }
    }
}
