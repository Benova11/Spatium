using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>One leg of the budget strip: its name and Δv, where it sits on the strip (0..1), the stages that fly it and what it lacks.</summary>
    public sealed class BudgetLegRow
    {
        public BudgetLegRow(string legId, string name, double deltaV, double start, double width, IReadOnlyList<int> stageIndices, double shortfall)
        {
            LegId = legId;
            Name = name;
            DeltaV = deltaV;
            Start = start;
            Width = width;
            StageIndices = stageIndices ?? Array.Empty<int>();
            Shortfall = shortfall;
        }

        public string LegId { get; }

        public string Name { get; }

        /// <summary>m/s.</summary>
        public double DeltaV { get; }

        /// <summary>Start along the strip, 0..1.</summary>
        public double Start { get; }

        /// <summary>Length along the strip, 0..1.</summary>
        public double Width { get; }

        /// <summary>The stages (activation indices, S1 = 0, firing order) whose Δv flies this leg.</summary>
        public IReadOnlyList<int> StageIndices { get; }

        /// <summary>Δv the leg lacks once the stages are spent, m/s (0: covered).</summary>
        public double Shortfall { get; }
    }
}
