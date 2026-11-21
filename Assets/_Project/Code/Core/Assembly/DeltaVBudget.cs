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
        /// <param name="liftOffThrustToWeight">The vehicle's lift-off T/W the ascent loss was estimated for (NaN: none).</param>
        public DeltaVBudget(MissionTargetDefinition target, IReadOnlyList<LegCoverage> legs, double required, double available,
            double liftOffThrustToWeight = double.NaN)
        {
            Target = target ?? MissionTargetDefinition.None;
            Legs = legs ?? Array.Empty<LegCoverage>();
            Required = required;
            Available = available;
            LiftOffThrustToWeight = liftOffThrustToWeight;
            for (int i = 0; i < Legs.Count; i++)
            {
                AscentLossModel loss = Legs[i].Leg.AscentLoss;
                if (!loss.Covers(liftOffThrustToWeight))
                {
                    BeyondEstimate = true;
                    EstimateFloor = loss.MinimumThrustToWeight;
                }
            }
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
        /// <summary>The lift-off T/W the ascent loss was estimated for.</summary>
        public double LiftOffThrustToWeight { get; }
        /// <summary>
        /// True when the lift-off T/W lies below the ascent-loss estimate's floor (<see cref="EstimateFloor"/>): the ascent leg (and
        /// <see cref="Required"/>) is then only the loss at the floor, a lower bound — the screen shows a caution, not a number.
        /// </summary>
        public bool BeyondEstimate { get; }
        /// <summary>The lift-off T/W below which the ascent estimate does not hold (NaN unless <see cref="BeyondEstimate"/>).</summary>
        public double EstimateFloor { get; } = double.NaN;
    }
}
