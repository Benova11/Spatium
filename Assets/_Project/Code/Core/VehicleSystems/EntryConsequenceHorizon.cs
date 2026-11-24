namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// How far a systems consequence matters around an entry (UX living-vehicle §5.1 rule 2; UX gate S6 blocker 3): from a lead before the entry
    /// interface on, and once down after it, the crew is out of the capsule by splashdown plus the recovery wait — a battery or a supply running out
    /// after that is no caution. Before the lead there is no horizon. Times are simulation seconds. Pure.
    /// </summary>
    public static class EntryConsequenceHorizon
    {
        /// <summary>
        /// The predicted splashdown: the interface (<paramref name="now"/> + <paramref name="timeToInterface"/>, negative once past) plus the entry's
        /// duration, never before now; NaN without an entry.
        /// </summary>
        public static double Splash(double now, double timeToInterface, double entryDuration) =>
            double.IsNaN(timeToInterface) ? double.NaN : System.Math.Max(now, now + timeToInterface + entryDuration);

        /// <summary>
        /// The time after which a consequence is not graded: <paramref name="downAt"/> (the splashdown, NaN while flying) plus the recovery wait once
        /// down; from <paramref name="lead"/> before the interface on, the predicted splashdown plus the wait; else +∞.
        /// </summary>
        public static double Of(double now, double timeToInterface, double entryDuration, double recoveryWait, double lead, double downAt)
        {
            if (!double.IsNaN(downAt))
            {
                return downAt + recoveryWait;
            }

            if (double.IsNaN(timeToInterface) || timeToInterface > lead)
            {
                return double.PositiveInfinity;
            }

            return Splash(now, timeToInterface, entryDuration) + recoveryWait;
        }

        /// <summary>A finite horizon: the entry is near or done, and the capsule-alone estimator speaks for the battery.</summary>
        public static bool Applies(double horizon) => !double.IsPositiveInfinity(horizon);

        /// <summary>A consequence at <paramref name="at"/> (s; NaN or +∞: none) matters: it comes no later than the horizon.</summary>
        public static bool Relevant(double at, double horizon) => at <= horizon;
    }
}
