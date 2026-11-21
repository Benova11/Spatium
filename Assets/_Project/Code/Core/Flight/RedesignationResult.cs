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

        /// <summary>
        /// The site's offset the move asks for, m: from where it was when APPROACH began (the footprint's centre) — so repeated clicks
        /// add up and stop at the footprint's edge (S4 T11).
        /// </summary>
        public double Requested { get; }

        /// <summary>The reachable footprint's half-width at the time, m.</summary>
        public double Reachable { get; }
    }
}
