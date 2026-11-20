namespace Spatium.Core.Planning
{
    /// <summary>
    /// A node's burn arithmetic (UX §3.4 rows <c>dv … of</c>, <c>burn</c>, <c>ign in</c>, <c>loss</c>; §12 <c>nodes[]</c>), an
    /// immutable value. The per-stage split is written into the caller's <see cref="BurnStageSegment"/> buffer.
    /// </summary>
    public readonly struct BurnEstimate
    {
        public BurnEstimate(
            double deltaV,
            double deltaVAvailable,
            double burnTime,
            double ignitionLead,
            double finiteBurnLoss,
            double periodFraction,
            int segmentCount,
            int ignitionsLeft,
            bool needsIgnition)
        {
            DeltaV = deltaV;
            DeltaVAvailable = deltaVAvailable;
            BurnTime = burnTime;
            IgnitionLead = ignitionLead;
            FiniteBurnLoss = finiteBurnLoss;
            PeriodFraction = periodFraction;
            SegmentCount = segmentCount;
            IgnitionsLeft = ignitionsLeft;
            NeedsIgnition = needsIgnition;
        }

        /// <summary><c>dv_mps</c>: the Δv asked for, m/s.</summary>
        public double DeltaV { get; }

        /// <summary><c>plan.dv_available_mps</c>: vacuum Δv the stages still hold after the earlier nodes, m/s.</summary>
        public double DeltaVAvailable { get; }

        /// <summary><c>plan.shortfall_mps</c> for this node: max(0, Δv − available), m/s.</summary>
        public double Shortfall => System.Math.Max(0.0, DeltaV - DeltaVAvailable);

        /// <summary>True when the stages cannot deliver the Δv (UX §4.4 caution).</summary>
        public bool IsShort => Shortfall > 0;

        /// <summary><c>burn_s</c>: ignition to cut-off, staging gaps included, s (of the Δv that can be delivered).</summary>
        public double BurnTime { get; }

        /// <summary>
        /// <c>ignition_lead_s</c>: t½, the time to expend half the Δv (gaps included) — ignite this long before the node
        /// (brief §B: t_start = t_n − t½; not half the burn time).
        /// </summary>
        public double IgnitionLead { get; }

        /// <summary><c>finite_burn_loss_mps</c>: Robbins' estimate ΔV·(n·t_b)²/24 for an inertially fixed burn centred on the node, m/s.</summary>
        public double FiniteBurnLoss { get; }

        /// <summary><c>burn_period_fraction</c>: t_b over the pre-burn period (0 on an open orbit).</summary>
        public double PeriodFraction { get; }

        /// <summary>How many <see cref="BurnStageSegment"/>s were written.</summary>
        public int SegmentCount { get; }

        /// <summary>
        /// <c>ignitions_left</c> on the first stage of the burn, counting the ignition this burn needs if it needs one; −1 when
        /// unlimited. (A burn starting on a running engine needs none.)
        /// </summary>
        public int IgnitionsLeft { get; }

        /// <summary>The first stage of the burn is not lit now, so the burn spends an ignition.</summary>
        public bool NeedsIgnition { get; }
    }
}
