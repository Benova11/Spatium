namespace Spatium.Core.Flight
{
    /// <summary>
    /// The pitch kick of a vehicle that brings only its lift-off thrust-to-weight (a design from the hall): the default kick,
    /// tuned on the reference vehicle, scaled by the excess thrust-to-weight over the reference's. The one home of
    /// the rule; the engine side's program source and the missions that fly a design both call it.
    /// </summary>
    public static class AscentKick
    {
        /// <summary>The derived kick is never smaller than this share of the default (a vehicle barely over T/W 1 still turns).</summary>
        public const double MinShare = 0.4;

        /// <summary>… and never larger than this share of it (a light, fast vehicle tips over into the dense air).</summary>
        public const double MaxShare = 1.2;

        /// <summary>
        /// The kick for a vehicle of lift-off thrust-to-weight <paramref name="thrustToWeight"/> (same unit as
        /// <paramref name="defaultKick"/>): <paramref name="defaultKick"/> (tuned at <paramref name="referenceThrustToWeight"/>)
        /// × (T/W − 1)/(T/W_ref − 1), within [<see cref="MinShare"/>, <see cref="MaxShare"/>] of the default (a T/W at or below 1
        /// gets the minimum). The excess thrust is what lifts the path out of the dense air: a vehicle with less of it climbs
        /// out more slowly, so the same kick lays it over sooner and lower; it needs a smaller one. Linear since S4 T10: the
        /// squared share gave LV-9 (1.32 against LV-1's 7° at 1.44) 3.72°, which flies the defaults to orbit with 24 m/s left on
        /// its second stage; the linear share gives 5.09°, near the defaults' best (4.5–5.4° all keep ≥ 100 m/s, 128 at 5.1°;
        /// the astrodynamics review asks ≥ 90). A NaN thrust-to-weight keeps the default.
        /// </summary>
        public static double Derived(double defaultKick, double referenceThrustToWeight, double thrustToWeight)
        {
            double excess = (thrustToWeight - 1.0) / (referenceThrustToWeight - 1.0);
            double share = excess;
            if (double.IsNaN(share))
            {
                return defaultKick;
            }

            return defaultKick * System.Math.Max(MinShare, System.Math.Min(MaxShare, share));
        }

        /// <summary>The fitted rule's scale: kick = <see cref="FittedScale"/>·(T/W − 1)^<see cref="FittedExponent"/>, degrees.</summary>
        public const double FittedScale = 20.8;

        /// <summary>The fitted rule's exponent (see <see cref="FittedScale"/>).</summary>
        public const double FittedExponent = 1.44;

        /// <summary>The fitted rule's kick is never under this, degrees (a vehicle barely over T/W 1 still turns) …</summary>
        public const double FittedMinimumDegrees = 0.5;

        /// <summary>… and never over this, degrees.</summary>
        public const double FittedMaximumDegrees = 30.0;

        /// <summary>
        /// The seed a trim search starts from (S7 T1; the autopilot spike's fit, 2026-11-28): the kick that kept the most Δv over 49 generated
        /// designs flown at a pitch-over of 35 m/s and a 40 kPa bucket, as a function of the lift-off thrust-to-weight alone —
        /// <see cref="FittedScale"/>·(T/W − 1)^<see cref="FittedExponent"/> degrees within [<see cref="FittedMinimumDegrees"/>,
        /// <see cref="FittedMaximumDegrees"/>], rad. A T/W at or below 1 (or NaN) gets the minimum. The linear <see cref="Derived"/> rule flies 3–6 of
        /// those designs; this one 15 alone, and it is only the search's first guess.
        /// </summary>
        public static double Fitted(double liftOffThrustToWeight)
        {
            double excess = liftOffThrustToWeight - 1.0;
            double degrees = excess > 0 ? FittedScale * System.Math.Pow(excess, FittedExponent) : FittedMinimumDegrees;
            return System.Math.Max(FittedMinimumDegrees, System.Math.Min(FittedMaximumDegrees, degrees)) * Math.MathD.DegreesToRadians;
        }
    }
}
