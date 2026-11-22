namespace Spatium.Core.Planning
{
    /// <summary>
    /// Closed-form entry estimates (pure formulas; M5 brief §H). Allen &amp; Eggers, "A Study of the Motion and Aerodynamic Heating of
    /// Ballistic Missiles Entering the Earth's Atmosphere at High Supersonic Speeds", NACA TR 1381 (1958): a ballistic body on a
    /// straight path through an exponential atmosphere ρ = ρ₀e^(−h/H), gravity neglected.
    /// </summary>
    public static class EntryEstimates
    {
        /// <summary>The peak deceleration n_max = V_E²·sin|γ|/(2e·H), m/s² (independent of β).</summary>
        public static double BallisticPeakDeceleration(double entrySpeed, double flightPathAngle, double scaleHeight) =>
            entrySpeed * entrySpeed * System.Math.Abs(System.Math.Sin(flightPathAngle)) / (2.0 * System.Math.E * scaleHeight);

        /// <summary>Where it occurs: h* = H·ln(ρ₀·H/(β·sin|γ|)), m (β = m/(C_D·A), kg/m²).</summary>
        public static double BallisticPeakDecelerationAltitude(double surfaceDensity, double scaleHeight, double ballisticCoefficient, double flightPathAngle) =>
            scaleHeight * System.Math.Log(surfaceDensity * scaleHeight / (ballisticCoefficient * System.Math.Abs(System.Math.Sin(flightPathAngle))));

        /// <summary>The speed on the ballistic path at density ρ: V = V_E·exp(−ρ·H/(2β·sin|γ|)), m/s.</summary>
        public static double BallisticSpeedAt(double entrySpeed, double density, double scaleHeight, double ballisticCoefficient, double flightPathAngle) =>
            entrySpeed * System.Math.Exp(-density * scaleHeight / (2.0 * ballisticCoefficient * System.Math.Abs(System.Math.Sin(flightPathAngle))));
    }
}
