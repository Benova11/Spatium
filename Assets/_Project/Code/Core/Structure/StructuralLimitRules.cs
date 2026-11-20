using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// The one rule (and the one table of per-module adjustments) that turns a part into joint limits (failure loads). A
    /// part is a thin-walled aluminium-alloy barrel of its bounding radius r whose wall t is the <b>smeared</b> thickness of
    /// a stiffened barrel (skin plus stringers and frames spread over the circumference); the material is
    /// E = <see cref="YoungsModulus"/>, allowable <see cref="AllowableStress"/>.
    /// <list type="bullet">
    /// <item><b>Wall sizing.</b> A part sized to its loads names a <i>design compression</i> N_d (its failure compression,
    /// N — e.g. 1.5 × the largest equivalent axial load N + 2M/r it must carry, the content builder's sizing margin: the
    /// <see cref="UltimateFactor"/> with ≈ 7 % headroom, so that load stays under the design limit): the wall is the t at which the barrel's
    /// buckling allowable N_c(t) equals N_d (<see cref="WallFor"/>), so the wall follows the load per circumference
    /// rather than a fixed r/t. A part that names none falls back to t = r / <see cref="RadiusPerWallThickness"/>.</item>
    /// <item><b>Compression</b> (NASA SP-8007, 1968 rev.): the classical buckling stress σ_cl = 0.605·E·t/r is knocked down
    /// by γ = 1 − 0.901·(1 − e^(−φ)), φ = √(r/t)/16 (≈ 0.37 at r/t = 370) for an unpressurised shell — an interstage,
    /// adapter, fairing, skirt — and, for a pressurised one (a part with a tank held at an ullage pressure,
    /// <see cref="TankModuleDefinition.UllagePressure"/>), by at least <see cref="PressurisedKnockdown"/> (SP-8007's
    /// pressure-stabilisation increment at a few bar); then capped by the material: σ_c = min(γ·σ_cl, σ_allow),
    /// N_c = σ_c·2πrt.</item>
    /// <item><b>Bending</b>: the same with SP-8007's bending knock-down γ_b = 1 − 0.731·(1 − e^(−φ)) (at least
    /// <see cref="PressurisedKnockdown"/> pressurised), M_b = σ_b·πr²t. The structural model lets compression and bending
    /// share the buckling allowance ((N − P)/N_c + M/M_b ≤ 1, P the pressure preload).</item>
    /// <item><b>Tension</b> N_t = σ_allow·2πrt; <b>shear</b> V = <see cref="ShearFraction"/>·N_t and <b>torsion</b>
    /// T = 2πr²t·(<see cref="ShearFraction"/>·σ_allow) (shear stress at half the allowable, a Tresca estimate; shear
    /// buckling of the skin is not modelled).</item>
    /// <item><b>Pressure preload.</b> A pressurised part's barrel carries the tension p·πr² of the pressure on its domes
    /// (<see cref="StructuralLimits.PressurePreload"/>): the structural model subtracts it from the compression the joint
    /// passes through that part's wall (2.5 bar on a 3.7 m barrel: 2.69 MN), and the wall is never thinner than its hoop
    /// stress needs at the ultimate factor (<see cref="HoopWall"/>).</item>
    /// </list>
    /// Then, per module (the one table): a <see cref="DecouplerModuleDefinition"/> part on the fallback wall is a separation
    /// joint, every component × <see cref="SeparationJointFactor"/> (a part sized to its loads states its own); an
    /// <see cref="EngineModuleDefinition"/> part's gimbal mount carries at least <see cref="EngineMountThrustFactor"/> × its
    /// vacuum thrust axially, that thrust times sin(gimbal range) (at least <see cref="MinimumMountGimbal"/>) in shear, and
    /// that shear on the part's half length in bending; a <see cref="LaunchClampModuleDefinition"/> part is ground support
    /// sized for whatever it holds (which the part cannot know): its limits are unbounded, so its connections are governed
    /// by the part on the other side.
    /// <para>These are failure loads. The design limit a player should respect is failure / <see cref="UltimateFactor"/>
    /// (NASA-STD-5001B's ultimate factor of safety): the read-out shows both. The wall's mass is not tied to t (dry masses
    /// are authored): a stated simplification.</para>
    /// </summary>
    public static class StructuralLimitRules
    {
        /// <summary>Young's modulus of the barrel material, Pa (2219/2195 aluminium-lithium alloy).</summary>
        public const double YoungsModulus = 73e9;

        /// <summary>Allowable (failure) stress of the barrel material, Pa (2219/2195 aluminium alloy, with margin).</summary>
        public const double AllowableStress = 250e6;

        /// <summary>The classical axial buckling coefficient of a cylinder, 1/√(3(1 − ν²)) at ν = 0.3.</summary>
        public const double ClassicalBucklingCoefficient = 0.605;

        /// <summary>The least buckling knock-down of a pressurised barrel (SP-8007: γ + Δγ at a few bar of ullage).</summary>
        public const double PressurisedKnockdown = 0.8;

        /// <summary>Ultimate factor of safety: failure load over design limit load (NASA-STD-5001B).</summary>
        public const double UltimateFactor = 1.4;

        /// <summary>Radius over the smeared wall thickness when a part names no design compression (5 mm on a 3.7 m barrel).</summary>
        public const double RadiusPerWallThickness = 370.0;

        /// <summary>Shear capacity over tension capacity.</summary>
        public const double ShearFraction = 0.5;

        /// <summary>A separation joint (decoupler, interstage ring) on the fallback wall carries this fraction of a barrel of its radius.</summary>
        public const double SeparationJointFactor = 0.6;

        /// <summary>An engine's mount carries at least this multiple of its vacuum thrust axially.</summary>
        public const double EngineMountThrustFactor = 2.0;

        /// <summary>The smallest gimbal range an engine mount is sized for in shear, rad (5°: fixed engines still see side loads).</summary>
        public const double MinimumMountGimbal = 5.0 * System.Math.PI / 180.0;

        /// <summary>SP-8007's axial-compression knock-down coefficient: γ = 1 − 0.901·(1 − e^(−φ)).</summary>
        public const double AxialKnockdownCoefficient = 0.901;

        /// <summary>SP-8007's bending knock-down coefficient: γ_b = 1 − 0.731·(1 − e^(−φ)).</summary>
        public const double BendingKnockdownCoefficient = 0.731;

        /// <summary>SP-8007's slenderness divisor: φ = √(r/t) / 16.</summary>
        public const double KnockdownSlendernessDivisor = 16.0;

        /// <summary>
        /// The smallest radius a part is sized at, m: a degenerate (zero-radius) part still gets finite, positive limits
        /// instead of a division by zero.
        /// </summary>
        public const double MinimumRadius = 0.01;

        /// <summary>
        /// Bisection steps in <see cref="WallFor"/>: each halves the bracket [0, r], so 200 is far past double precision (≈ 60
        /// suffice) — a fixed count keeps the result deterministic.
        /// </summary>
        const int WallBisectionSteps = 200;

        /// <summary>The limits of a part of bounding radius <paramref name="radius"/> and length <paramref name="length"/>, m, carrying <paramref name="modules"/>, on the fallback wall r/370.</summary>
        public static StructuralLimits For(double radius, double length, IReadOnlyList<IPartModuleDefinition> modules)
        {
            double r = System.Math.Max(radius, MinimumRadius);
            return Build(r, length, modules, r / RadiusPerWallThickness, SeparationJointFactor);
        }

        /// <summary>
        /// The limits of a part sized to fail in compression at <paramref name="designCompression"/>, N (its wall from
        /// <see cref="WallFor"/>; no separation-joint reduction — the design compression is the joint's own).
        /// </summary>
        public static StructuralLimits ForDesignCompression(double radius, double length, IReadOnlyList<IPartModuleDefinition> modules, double designCompression)
        {
            double r = System.Math.Max(radius, MinimumRadius);
            return Build(r, length, modules, WallFor(r, designCompression, UllagePressure(modules)), 1.0);
        }

        /// <summary>
        /// The smeared wall thickness, m, at which a barrel of radius <paramref name="radius"/> held at
        /// <paramref name="pressure"/>, Pa (0: unpressurised), buckles in compression at <paramref name="compression"/>, N.
        /// </summary>
        public static double WallFor(double radius, double compression, double pressure)
        {
            if (!(compression > 0))
            {
                throw new System.ArgumentOutOfRangeException(nameof(compression), "A design compression is positive.");
            }

            // N_c(t) rises monotonically with t (γ rises as r/t falls): bisect, deterministically.
            double low = 0, high = radius;
            for (int i = 0; i < WallBisectionSteps; i++)
            {
                double mid = 0.5 * (low + high);
                if (CompressionCapacity(radius, mid, pressure) < compression) low = mid; else high = mid;
            }

            return high;
        }

        /// <summary>
        /// The thinnest wall, m, that holds <paramref name="pressure"/> in hoop stress at the ultimate factor:
        /// t = 1.4·p·r/σ_allow (hoop stress is not otherwise checked; 2.75 mm for 2.5 bar on a 3.93 m barrel).
        /// </summary>
        public static double HoopWall(double radius, double pressure) => UltimateFactor * pressure * radius / AllowableStress;

        /// <summary>A barrel's buckling allowable in compression, N: min(γ·0.605·E·t/r, σ_allow)·2πrt.</summary>
        public static double CompressionCapacity(double radius, double wall, double pressure) =>
            Stress(AxialKnockdown(radius / wall, pressure), radius, wall) * 2 * System.Math.PI * radius * wall;

        /// <summary>A barrel's buckling allowable in bending, N·m: min(γ_b·0.605·E·t/r, σ_allow)·πr²t.</summary>
        public static double BendingCapacity(double radius, double wall, double pressure) =>
            Stress(BendingKnockdown(radius / wall, pressure), radius, wall) * System.Math.PI * radius * radius * wall;

        /// <summary>SP-8007's axial-compression knock-down at <paramref name="radiusPerWall"/> = r/t (at least <see cref="PressurisedKnockdown"/> when <paramref name="pressure"/> &gt; 0).</summary>
        public static double AxialKnockdown(double radiusPerWall, double pressure)
        {
            double gamma = 1 - AxialKnockdownCoefficient * (1 - SlendernessDecay(radiusPerWall));
            return pressure > 0 ? System.Math.Max(gamma, PressurisedKnockdown) : gamma;
        }

        /// <summary>SP-8007's bending knock-down at r/t (at least <see cref="PressurisedKnockdown"/> when pressurised).</summary>
        public static double BendingKnockdown(double radiusPerWall, double pressure)
        {
            double gamma = 1 - BendingKnockdownCoefficient * (1 - SlendernessDecay(radiusPerWall));
            return pressure > 0 ? System.Math.Max(gamma, PressurisedKnockdown) : gamma;
        }

        /// <summary>e^(−φ), φ = √(r/t) / <see cref="KnockdownSlendernessDivisor"/>.</summary>
        static double SlendernessDecay(double radiusPerWall) => System.Math.Exp(-System.Math.Sqrt(radiusPerWall) / KnockdownSlendernessDivisor);

        /// <summary>The highest ullage pressure among the part's tanks, Pa; 0 for a part without a pressurised tank.</summary>
        public static double UllagePressure(IReadOnlyList<IPartModuleDefinition> modules)
        {
            double pressure = 0;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is TankModuleDefinition tank)
                {
                    pressure = System.Math.Max(pressure, tank.UllagePressure);
                }
            }

            return pressure;
        }

        static double Stress(double knockdown, double radius, double wall) =>
            System.Math.Min(knockdown * ClassicalBucklingCoefficient * YoungsModulus * wall / radius, AllowableStress);

        static StructuralLimits Build(double r, double length, IReadOnlyList<IPartModuleDefinition> modules, double wall, double separationFactor)
        {
            double pressure = UllagePressure(modules);
            wall = System.Math.Max(wall, HoopWall(r, pressure));
            double tension = AllowableStress * 2 * System.Math.PI * r * wall;
            double compression = CompressionCapacity(r, wall, pressure);
            double bending = BendingCapacity(r, wall, pressure);
            double shear = ShearFraction * tension;
            double torsion = 2 * System.Math.PI * r * r * wall * ShearFraction * AllowableStress;
            double preload = pressure * System.Math.PI * r * r;

            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is DecouplerModuleDefinition)
                {
                    tension *= separationFactor;
                    compression *= separationFactor;
                    bending *= separationFactor;
                    shear *= separationFactor;
                    torsion *= separationFactor;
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

            return new StructuralLimits(compression, tension, shear, bending, torsion, preload);
        }
    }
}
