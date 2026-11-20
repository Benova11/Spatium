using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The Δv budget strip (UX §8): the propulsive stages, in firing order with their Δv as configured, poured into the
    /// target's legs in flight order (a stage may span legs; a leg may take several stages). <see cref="Margin"/> =
    /// available − required (negative: short).
    /// </summary>
    public sealed class DeltaVBudget
    {
        public DeltaVBudget(MissionTargetDefinition target, IReadOnlyList<LegCoverage> legs, double required, double available)
        {
            Target = target ?? MissionTargetDefinition.None;
            Legs = legs ?? Array.Empty<LegCoverage>();
            Required = required;
            Available = available;
        }

        public MissionTargetDefinition Target { get; }
        public IReadOnlyList<LegCoverage> Legs { get; }
        /// <summary>Sum of the legs, m/s.</summary>
        public double Required { get; }
        /// <summary>Sum of the stages' Δv as configured, m/s.</summary>
        public double Available { get; }
        /// <summary>Available − required, m/s.</summary>
        public double Margin => Available - Required;
        /// <summary>The amount short, m/s (0 when the design reaches the target).</summary>
        public double Shortfall => Margin < 0 ? -Margin : 0;
        public bool IsEstimate => Target.IsEstimate;
    }
}
