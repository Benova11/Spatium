using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>How a target leg is flown (UX <c>target.legs[]</c>): the stages covering it and what is left short.</summary>
    public sealed class LegCoverage
    {
        public LegCoverage(MissionLegDefinition leg, IReadOnlyList<StageShare> coveredBy, double shortfall)
        {
            Leg = leg;
            CoveredBy = coveredBy ?? Array.Empty<StageShare>();
            Shortfall = shortfall;
        }

        public MissionLegDefinition Leg { get; }
        /// <summary>The stages (firing order) whose Δv flies this leg, with each one's share.</summary>
        public IReadOnlyList<StageShare> CoveredBy { get; }
        /// <summary>Δv the leg still lacks once the stages are spent, m/s (0 when covered).</summary>
        public double Shortfall { get; }
    }
}
