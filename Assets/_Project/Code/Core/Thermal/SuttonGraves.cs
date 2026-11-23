namespace Spatium.Core.Thermal
{
    /// <summary>
    /// The Sutton–Graves stagnation-point convective heating correlation (cold wall), q̇ = k·√(ρ/R_n)·V³ (Sutton &amp; Graves, "A General
    /// Stagnation-Point Convective-Heating Equation for Arbitrary Gas Mixtures", NASA TR R-376, 1971). Pure.
    /// </summary>
    public static class SuttonGraves
    {
        /// <summary>k for Earth air, kg^½/m (NASA TR R-376: 1.7415e-4 in SI). The body asset's default; the atmosphere carries it.</summary>
        public const double EarthAir = 1.7415e-4;

        /// <summary>The stagnation flux, W/m², for density <paramref name="density"/> (kg/m³), nose radius <paramref name="noseRadius"/> (m) and speed <paramref name="speed"/> (m/s).</summary>
        public static double StagnationFlux(double constant, double density, double noseRadius, double speed) =>
            density > 0 && noseRadius > 0 ? constant * System.Math.Sqrt(density / noseRadius) * speed * speed * speed : 0;
    }
}
