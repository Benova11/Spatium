namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The aerodynamic-load caution (UX spec §2.5, M2): the product of dynamic pressure and angle of attack, q·α in kPa·deg —
    /// the classic launch-vehicle measure of the side load the air puts on the stack. Raised above a threshold and cleared
    /// below a fraction of it, so a value sitting on the threshold does not flicker. Pure functions.
    /// </summary>
    public static class AerodynamicLoadRule
    {
        const double PascalsPerKilopascal = 1000.0;
        const double DegreesPerRadian = 180.0 / System.Math.PI;

        /// <summary>q·α in kPa·deg from q in Pa and α in rad; 0 when either is unknown.</summary>
        public static double QAlpha(double dynamicPressure, double angleOfAttack)
        {
            double value = dynamicPressure / PascalsPerKilopascal * angleOfAttack * DegreesPerRadian;
            return double.IsNaN(value) ? 0.0 : value;
        }

        /// <summary>
        /// Whether the caution holds: it rises when q·α exceeds <paramref name="threshold"/> and, once raised, holds until q·α
        /// falls below <paramref name="clearFraction"/> × the threshold.
        /// </summary>
        /// <param name="wasActive">The caution's state before this evaluation.</param>
        /// <param name="qAlpha">q·α now, kPa·deg.</param>
        /// <param name="threshold">kPa·deg.</param>
        /// <param name="clearFraction">0..1 of the threshold.</param>
        public static bool Caution(bool wasActive, double qAlpha, double threshold, double clearFraction) =>
            wasActive ? qAlpha >= threshold * clearFraction : qAlpha > threshold;
    }
}
