using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>How a target leg is flown (UX <c>target.legs[]</c>): the stages covering it and what is left short.</summary>
    public sealed class LegCoverage
    {
        /// <param name="deltaV">The leg's Δv for this vehicle (<see cref="MissionLegDefinition.DeltaVFor"/>); NaN: the leg's own.</param>
        public LegCoverage(MissionLegDefinition leg, IReadOnlyList<StageShare> coveredBy, double shortfall, double deltaV = double.NaN)
        {
            Leg = leg;
            DeltaV = double.IsNaN(deltaV) ? leg.DeltaV : deltaV;
            CoveredBy = coveredBy ?? Array.Empty<StageShare>();
            Shortfall = shortfall;
        }

        public MissionLegDefinition Leg { get; }
        /// <summary>The leg's Δv for this vehicle (an ascent leg includes its lift-off-T/W loss), m/s.</summary>
        public double DeltaV { get; }
        /// <summary>The stages (firing order) whose Δv flies this leg, with each one's share.</summary>
        public IReadOnlyList<StageShare> CoveredBy { get; }
        /// <summary>Δv the leg still lacks once the stages are spent, m/s (0 when covered).</summary>
        public double Shortfall { get; }
    }
}
