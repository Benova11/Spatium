namespace Spatium.Core.Propulsion
{
    /// <summary>
    /// Where in the coming step to cut the engines so that the Δv still to come (this step's share plus the whole spool-down)
    /// is a wanted amount (brief §B "cut-off within the step", with tail-off anticipation): an immutable value from
    /// <see cref="ICutOffForecast.Plan"/>. Speeds are along the thrust, m/s.
    /// </summary>
    public readonly struct CutOffPlan
    {
        public CutOffPlan(double fraction, double atStart, double atEnd)
        {
            Fraction = fraction;
            AtStart = atStart;
            AtEnd = atEnd;
        }

        /// <summary>
        /// The share of the step to run before the cut, 0…1: 1 means "do not cut in this step" (even a cut at its end leaves Δv
        /// short); 0 means "cut at its start" (already at or past the wanted amount).
        /// </summary>
        public double Fraction { get; }

        /// <summary>The Δv still to come if the engines are cut at the step's start.</summary>
        public double AtStart { get; }

        /// <summary>The Δv still to come if they are cut at its end (NaN when not computed: far from the cut).</summary>
        public double AtEnd { get; }

        /// <summary>True when the cut falls in this step.</summary>
        public bool CutsInStep => Fraction < 1;
    }
}
