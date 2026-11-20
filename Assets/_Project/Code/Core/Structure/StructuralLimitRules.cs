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
    /// <para>Checked on LV-1 (<c>StructureMissionTests</c>): the nominal ascent peaks at 56 % (compression where the
    /// thrust enters the lower tank, full thrust before the 4 g limit) and every other joint lower; a step to full gimbal
    /// at full thrust bends the 3.93 m barrel to ≈ 56 %; a pitch-over of 60° or more off the prograde near max-Q breaks it
    /// in bending. A held 12° at max-Q stays under 10 % in bending, because the aerodynamics carry cross-flow normal force
    /// only (∝ sin²α, no slender-body lift ∝ α): when that lift is modelled, <see cref="BendingKnockdown"/> is the number
    /// to revisit.</para>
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
