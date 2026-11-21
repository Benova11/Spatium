using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDeltaVBudget"/>: walk the legs in flight order and the propulsive stages in firing order,
    /// each stage's Δv as configured (finite only) poured into the current leg until it is full, the remainder carried into
    /// the next leg. A leg of 0 m/s (entry) is covered by nothing and short of nothing. An ascent leg's Δv is its own plus the
    /// loss for the design's lift-off T/W (<see cref="MissionLegDefinition.DeltaVFor"/>).
    /// </summary>
    public sealed class DeltaVBudgetCalculator : IDeltaVBudget
    {
        const double Epsilon = 1e-9;

        public DeltaVBudget Assign(StagePerformance performance, MissionTargetDefinition target)
        {
            target = target ?? MissionTargetDefinition.None;
            var stages = new List<int>();
            var remaining = new List<double>();
            double available = 0;
            for (int s = 0; s < performance.Stages.Count; s++)
            {
                StageReadout stage = performance.Stages[s];
                if (stage.IsPropulsive && stage.DeltaV > 0 && !double.IsInfinity(stage.DeltaV))
                {
                    stages.Add(s);
                    remaining.Add(stage.DeltaV);
                    available += stage.DeltaV;
                }
            }

            var legs = new List<LegCoverage>(target.Legs.Count);
            double liftOff = performance.LiftOffTwr;
            double required = 0;
            int current = 0;
            for (int l = 0; l < target.Legs.Count; l++)
            {
                MissionLegDefinition leg = target.Legs[l];
                double legDeltaV = leg.DeltaVFor(liftOff);
                required += legDeltaV;
                double need = legDeltaV;
                var shares = new List<StageShare>();
                while (need > Epsilon && current < stages.Count)
                {
                    double take = System.Math.Min(need, remaining[current]);
                    shares.Add(new StageShare(stages[current], take));
                    need -= take;
                    remaining[current] -= take;
                    if (remaining[current] <= Epsilon)
                    {
                        current++;
                    }
                }

                legs.Add(new LegCoverage(leg, shares, need > Epsilon ? need : 0, legDeltaV));
            }

            return new DeltaVBudget(target, legs, required, available, liftOff);
        }
    }
}
