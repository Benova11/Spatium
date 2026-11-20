namespace Spatium.Core.Flight
{
    /// <summary>
    /// The pitch kick of a vehicle that brings only its lift-off thrust-to-weight (a design from the hall): the default kick,
    /// tuned on the reference vehicle, scaled by the square of the excess thrust-to-weight over the reference's. The one home of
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
        /// × ((T/W − 1)/(T/W_ref − 1))², within [<see cref="MinShare"/>, <see cref="MaxShare"/>] of the default (a T/W at or below 1
        /// gets the minimum). The excess thrust is what lifts the path out of the dense air: a vehicle with less of it climbs
        /// out more slowly, so the same kick lays it over sooner and lower; it needs a smaller one. The square is fitted to the two
        /// stock vehicles' tuned kicks (LV-1: 7° at 1.44; LV-9: 3.5° at 1.32, flown 3–4°; the rule gives it 3.75°, which reaches
        /// orbit with the default pitch-over and q limit). A NaN thrust-to-weight keeps the default.
        /// </summary>
        public static double Derived(double defaultKick, double referenceThrustToWeight, double thrustToWeight)
        {
            double excess = (thrustToWeight - 1.0) / (referenceThrustToWeight - 1.0);
            double share = excess * System.Math.Abs(excess);
            if (double.IsNaN(share))
            {
                return defaultKick;
            }

            return defaultKick * System.Math.Max(MinShare, System.Math.Min(MaxShare, share));
        }
    }
}
