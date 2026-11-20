using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Everything the engineering column and the overlays read for one design (<see cref="IDesignAnalysis"/>), SI, vehicle
    /// frame (+Z up the stack; heights = z − <see cref="DesignGeometry.DatumZ"/>). Loose parts are out of every figure.
    /// </summary>
    public sealed class DesignReadout
    {
        public DesignReadout(VehicleDesign design, int partCount, int partLimit, DesignGeometry geometry, StagePerformance performance,
            CentresReadout centres, IReadOnlyList<LoadCase> loadCases, IReadOnlyList<ConnectionPrediction> connections, DeltaVBudget budget)
        {
            Design = design;
            PartCount = partCount;
            PartLimit = partLimit;
            Geometry = geometry;
            Performance = performance ?? StagePerformance.Empty;
            Centres = centres ?? CentresReadout.None;
            LoadCases = loadCases ?? Array.Empty<LoadCase>();
            Connections = connections ?? Array.Empty<ConnectionPrediction>();
            Budget = budget;
        }

        /// <summary>The design analysed (compare with the editor's to know if it is current).</summary>
        public VehicleDesign Design { get; }
        /// <summary>Connected parts (the vehicle's part count).</summary>
        public int PartCount { get; }
        public int PartLimit { get; }
        /// <summary>Placements, nodes, height, max diameter, datum.</summary>
        public DesignGeometry Geometry { get; }
        /// <summary>Stages and totals (mass wet/dry, Δv as configured and vacuum, lift-off TWR).</summary>
        public StagePerformance Performance { get; }
        /// <summary>CoM wet/dry/track, CoT and thrust line, CoP and control authority (<see cref="CentresReadout.None"/> in an empty hall).</summary>
        public CentresReadout Centres { get; }
        /// <summary>The evaluated load cases: Pad, Lift-off, Max-Q, then each propulsive stage's burnout.</summary>
        public IReadOnlyList<LoadCase> LoadCases { get; }
        /// <summary>Every connection of the vehicle (one per non-root connected part), in part order.</summary>
        public IReadOnlyList<ConnectionPrediction> Connections { get; }
        /// <summary>The Δv budget strip against the chosen target.</summary>
        public DeltaVBudget Budget { get; }
    }
}
