namespace Spatium.Core.Recovery
{
    /// <summary>
    /// The descent under canopy at equilibrium (UX gate S6 re-run C2: <c>next: splashdown est.</c> from the chute model, not altitude over the
    /// sink rate): weight balanced by drag, m·g = ½·ρ·v²·C_D·A, so v = √(2mg / (ρ·C_D·A)). The time to the ground integrates that rate down
    /// through the air, with the density between here and the ground taken as exponential in height (ρ(z) = ρ_here·e^(z/H), z fallen,
    /// H = height / ln(ρ_ground / ρ_here)): v(z) = v_here·e^(−z/2H), so t = (2H / v_here)·(√(ρ_ground/ρ_here) − 1) — height / v_here in uniform air.
    /// Stated: the canopy's drag at its full area (the reefed stage lasts seconds), the capsule's own drag and the deceleration to equilibrium left
    /// out. Pure, SI.
    /// </summary>
    public static class ParachuteDescent
    {
        /// <summary>The equilibrium (terminal) sink rate, m/s, of <paramref name="mass"/> kg in <paramref name="gravity"/> m/s² under a drag area
        /// C_D·A of <paramref name="dragArea"/> m² in air of <paramref name="density"/> kg/m³; NaN without air or canopy.</summary>
        public static double EquilibriumSinkRate(double mass, double gravity, double density, double dragArea) =>
            density > 0 && dragArea > 0 && mass > 0 && gravity > 0 ? System.Math.Sqrt(2.0 * mass * gravity / (density * dragArea)) : double.NaN;

        /// <summary>
        /// Seconds to fall <paramref name="height"/> m at the equilibrium rate, from air of <paramref name="densityHere"/> to
        /// <paramref name="densityGround"/> kg/m³ at the ground (exponential between; uniform when not denser below); NaN when unknown.
        /// </summary>
        public static double TimeToGround(double height, double mass, double gravity, double dragArea, double densityHere, double densityGround)
        {
            double here = EquilibriumSinkRate(mass, gravity, densityHere, dragArea);
            if (double.IsNaN(here) || double.IsNaN(height))
            {
                return double.NaN;
            }

            if (!(height > 0))
            {
                return 0.0;
            }

            double ratio = densityGround / densityHere;
            if (!(ratio > 1.0 + 1e-9) || double.IsInfinity(ratio))
            {
                return height / here;
            }

            double scale = height / System.Math.Log(ratio);
            return 2.0 * scale / here * (System.Math.Sqrt(ratio) - 1.0);
        }
    }
}
