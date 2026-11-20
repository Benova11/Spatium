using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// The one rule (and the one table of per-module adjustments) that gives a part plausible joint limits when none are
    /// authored. A part is treated as a thin-walled aluminium-alloy barrel of its bounding radius r:
    /// <list type="bullet">
    /// <item>equivalent wall t = r / <see cref="RadiusPerWallThickness"/> (5 mm on a 3.7 m barrel — skin plus smeared
    /// stringers of a pressure-stabilised tank) at an allowable stress σ = <see cref="AllowableStress"/>;</item>
    /// <item>tension N_t = σ·2πrt (the ring's area at the allowable);</item>
    /// <item>compression N_c = <see cref="CompressionKnockdown"/>·N_t (shell buckling: a thin cylinder fails well below the
    /// classical buckling load; NASA SP-8007's knock-down for a pressurised barrel);</item>
    /// <item>bending M = <see cref="BendingKnockdown"/>·σ·πr²t (the section modulus πr²t at the allowable, knocked down
    /// for buckling of the compression side);</item>
    /// <item>shear V = <see cref="ShearFraction"/>·N_t and torsion T = 2πr²t·(<see cref="ShearFraction"/>·σ) (shear
    /// stress at half the allowable, a Tresca estimate).</item>
    /// </list>
    /// Then, per module (the one table): a <see cref="DecouplerModuleDefinition"/> part is a separation joint, every
    /// component × <see cref="SeparationJointFactor"/>; an <see cref="EngineModuleDefinition"/> part's gimbal mount carries
    /// at least <see cref="EngineMountThrustFactor"/> × its vacuum thrust axially, that thrust times sin(gimbal range) (at
    /// least <see cref="MinimumMountGimbal"/>) in shear, and that shear on the part's half length in bending; a
    /// <see cref="LaunchClampModuleDefinition"/> part is ground support sized for whatever it holds (which the part cannot
    /// know): its limits are unbounded, so its connections are governed by the part on the other side.
    /// <para>The knock-downs sit where NASA SP-8007 puts a barrel of r/t = 370: bending γ = 1 − 0.731(1 − e^(−√(r/t)/16))
    /// ≈ 0.49; axial compression γ ≈ 0.37 unpressurised, ≈ 0.8 with the pressure-stabilisation increment of a tank at a few
    /// bar. The structural model lets compression and bending share the buckling allowance (N/N_c + M/M_b ≤ 1).</para>
    /// <para>Checked on LV-1 with slender-body aerodynamics (<c>StructureMissionTests</c>): the nominal ascent peaks at
    /// 57 % (compression plus the pitch-kick's bending where the thrust enters the lower tank); a held 12° off the prograde
    /// at max-Q (≈ 17° flown) reaches ≈ 90 % and holds; 20° (≈ 27° flown) breaks it at the interstage; a pitch-over of 60°
    /// breaks it within 2 s. Making a held 12° break would need the interstage's bending allowance roughly halved
    /// (or an unpressurised monocoque buckling rule, which also fails the nominal compression): not done.</para>
    /// </summary>
    public static class StructuralLimitRules
    {
        /// <summary>Allowable stress of the barrel material, Pa (2219/2195 aluminium alloy, with margin).</summary>
        public const double AllowableStress = 250e6;

        /// <summary>Radius over the equivalent wall thickness.</summary>
        public const double RadiusPerWallThickness = 370.0;

        /// <summary>Compression over tension capacity (shell-buckling knock-down of a pressure-stabilised barrel).</summary>
        public const double CompressionKnockdown = 0.8;

        /// <summary>Bending capacity over the section modulus at the allowable (compression-side buckling).</summary>
        public const double BendingKnockdown = 0.5;

        /// <summary>Shear capacity over tension capacity.</summary>
        public const double ShearFraction = 0.5;

        /// <summary>A separation joint (decoupler, interstage ring) carries this fraction of a barrel of its radius.</summary>
        public const double SeparationJointFactor = 0.6;

        /// <summary>An engine's mount carries at least this multiple of its vacuum thrust axially.</summary>
        public const double EngineMountThrustFactor = 2.0;

        /// <summary>The smallest gimbal range an engine mount is sized for in shear, rad (5°: fixed engines still see side loads).</summary>
        public const double MinimumMountGimbal = 5.0 * System.Math.PI / 180.0;

        /// <summary>The limits for a part of bounding radius <paramref name="radius"/> and length <paramref name="length"/>, m, carrying <paramref name="modules"/>.</summary>
        public static StructuralLimits For(double radius, double length, IReadOnlyList<IPartModuleDefinition> modules)
        {
            double r = System.Math.Max(radius, 0.01);
            double wall = r / RadiusPerWallThickness;
            double tension = AllowableStress * 2 * System.Math.PI * r * wall;
            double compression = CompressionKnockdown * tension;
            double bending = BendingKnockdown * AllowableStress * System.Math.PI * r * r * wall;
            double shear = ShearFraction * tension;
            double torsion = 2 * System.Math.PI * r * r * wall * ShearFraction * AllowableStress;

            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is DecouplerModuleDefinition)
                {
                    tension *= SeparationJointFactor;
                    compression *= SeparationJointFactor;
                    bending *= SeparationJointFactor;
                    shear *= SeparationJointFactor;
                    torsion *= SeparationJointFactor;
                }
                else if (modules[m] is LaunchClampModuleDefinition)
                {
                    return new StructuralLimits(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity,
                        double.PositiveInfinity, double.PositiveInfinity);
                }
                else if (modules[m] is EngineModuleDefinition engine)
                {
                    double axial = EngineMountThrustFactor * engine.VacuumThrust;
                    double side = axial * System.Math.Sin(System.Math.Max(engine.GimbalRange, MinimumMountGimbal));
                    tension = System.Math.Max(tension, axial);
                    compression = System.Math.Max(compression, axial);
                    shear = System.Math.Max(shear, side);
                    bending = System.Math.Max(bending, side * 0.5 * length);
                    torsion = System.Math.Max(torsion, side * r);
                }
            }

            return new StructuralLimits(compression, tension, shear, bending, torsion);
        }
    }
}
