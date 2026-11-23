namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The crew's acceleration against its limit (saved; UX return-and-entry §12 "Crew g limit", §20.1; written by
    /// <see cref="CrewLoadRule.Step"/> from the thermal phase): the run above the limit now, and the last run that lasted longer than the
    /// limit's tolerance — a counted exceedance with its peak and duration.
    /// </summary>
    public sealed class CrewLoadRecord
    {
        /// <summary>How long the sensed acceleration has been above the limit in the run now, s (0 below it).</summary>
        public double OverLimitTime { get; set; }

        /// <summary>The peak sensed acceleration of the run now, m/s² (0 below the limit).</summary>
        public double OverLimitPeak { get; set; }

        /// <summary>How many runs above the limit have lasted longer than its tolerance (each counted once, when it ends).</summary>
        public int Exceedances { get; set; }

        /// <summary>The last counted run's peak, m/s².</summary>
        public double LastExceedancePeak { get; set; }

        /// <summary>The last counted run's duration, s.</summary>
        public double LastExceedanceDuration { get; set; }
    }
}
