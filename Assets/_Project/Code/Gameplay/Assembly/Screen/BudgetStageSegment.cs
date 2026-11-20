namespace Spatium.Gameplay.Assembly
{
    /// <summary>One propulsive stage's bar on the budget strip: its activation index, Δv as configured and its place along the strip (0..1).</summary>
    public readonly struct BudgetStageSegment
    {
        public BudgetStageSegment(int stageIndex, double deltaV, double start, double width)
        {
            StageIndex = stageIndex;
            DeltaV = deltaV;
            Start = start;
            Width = width;
        }

        /// <summary>Activation index (S1 = 0).</summary>
        public int StageIndex { get; }

        /// <summary>m/s.</summary>
        public double DeltaV { get; }

        /// <summary>Start along the strip, 0..1.</summary>
        public double Start { get; }

        /// <summary>Length along the strip, 0..1.</summary>
        public double Width { get; }
    }
}
