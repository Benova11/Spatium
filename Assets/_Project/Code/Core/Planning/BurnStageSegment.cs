namespace Spatium.Core.Planning
{
    /// <summary>One stage's share of a node's burn (UX §12 <c>burn_split[]</c>), an immutable value.</summary>
    public readonly struct BurnStageSegment
    {
        public BurnStageSegment(int activation, string engineName, double deltaV, double burnTime, double startOffset, double gapBefore)
        {
            Activation = activation;
            EngineName = engineName;
            DeltaV = deltaV;
            BurnTime = burnTime;
            StartOffset = startOffset;
            GapBefore = gapBefore;
        }

        /// <summary>The stage's activation index (S1 = 0), as <c>StageSummary.Activation</c>.</summary>
        public int Activation { get; }

        /// <summary>Its first engine's definition name (presentation picks the label).</summary>
        public string EngineName { get; }

        /// <summary><c>dv_mps</c>: Δv this stage delivers in the burn, m/s.</summary>
        public double DeltaV { get; }

        /// <summary><c>burn_s</c>: time this stage fires in the burn, s.</summary>
        public double BurnTime { get; }

        /// <summary>When it lights, s after the burn's ignition.</summary>
        public double StartOffset { get; }

        /// <summary>The staging coast before it lights, s (0 for the first).</summary>
        public double GapBefore { get; }
    }
}
