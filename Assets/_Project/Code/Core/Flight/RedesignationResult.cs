namespace Spatium.Core.Flight
{
    /// <summary>A redesignation's result: the outcome, the move asked for and the reach there was (m), an immutable value.</summary>
    public readonly struct RedesignationResult
    {
        public RedesignationResult(RedesignationOutcome outcome, double requested, double reachable)
        {
            Outcome = outcome;
            Requested = requested;
            Reachable = reachable;
        }

        public RedesignationOutcome Outcome { get; }

        /// <summary>The distance of the move asked for, m.</summary>
        public double Requested { get; }

        /// <summary>The reachable footprint's half-width at the time, m.</summary>
        public double Reachable { get; }
    }
}
