namespace Spatium.Core.Planning
{
    /// <summary>The result of one plan edit (an immutable value).</summary>
    public readonly struct PlanEditResult
    {
        public PlanEditResult(PlanEditOutcome outcome, int nodeId, double time, bool clamped, bool reanchored, int revision)
        {
            Outcome = outcome;
            NodeId = nodeId;
            Time = time;
            Clamped = clamped;
            Reanchored = reanchored;
            Revision = revision;
        }

        public PlanEditOutcome Outcome { get; }

        /// <summary>True when the edit was applied.</summary>
        public bool Applied => Outcome == PlanEditOutcome.Applied;

        /// <summary>The node edited (the new id for an add); 0 when none.</summary>
        public int NodeId { get; }

        /// <summary>The node's time after the edit, s since J2000 (NaN when none).</summary>
        public double Time { get; }

        /// <summary>A move stopped at the present or a neighbouring node (UX §3.2 "stops with a tick").</summary>
        public bool Clamped { get; }

        /// <summary>
        /// The node moved into a patch about another body: its inertial Δv vector was kept and its components re-expressed in
        /// the new body's basis (brief §B; the UI flags it).
        /// </summary>
        public bool Reanchored { get; }

        /// <summary>The plan's revision after the edit.</summary>
        public int Revision { get; }

        internal static PlanEditResult Refused(PlanEditOutcome outcome, int nodeId, int revision) =>
            new PlanEditResult(outcome, nodeId, double.NaN, false, false, revision);
    }
}
