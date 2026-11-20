using System.Collections.Generic;
using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Lays Core's <see cref="DeltaVBudget"/> out as the strip (UX §8): legs in flight order and the propulsive stages in firing
    /// order, cumulated on one scale (the larger of required and available), each leg naming the stages Core poured into it.
    /// Pure; the one place the strip's geometry is decided.
    /// </summary>
    public static class BudgetStripBuilder
    {
        public static BudgetStrip Build(DeltaVBudget budget, StagePerformance stages)
        {
            if (budget == null || budget.Target.Legs.Count == 0)
            {
                return BudgetStrip.None;
            }

            double scale = System.Math.Max(budget.Required, budget.Available);
            double unit = scale > 0 ? 1.0 / scale : 0;

            var legs = new List<BudgetLegRow>(budget.Legs.Count);
            double at = 0;
            for (int i = 0; i < budget.Legs.Count; i++)
            {
                LegCoverage coverage = budget.Legs[i];
                var covering = new List<int>(coverage.CoveredBy.Count);
                for (int s = 0; s < coverage.CoveredBy.Count; s++)
                {
                    if (coverage.CoveredBy[s].DeltaV > 0 && !covering.Contains(coverage.CoveredBy[s].StageIndex))
                    {
                        covering.Add(coverage.CoveredBy[s].StageIndex);
                    }
                }

                double dv = coverage.Leg.DeltaV;
                legs.Add(new BudgetLegRow(coverage.Leg.Id, coverage.Leg.Name, dv, at * unit, dv * unit, covering, coverage.Shortfall));
                at += dv;
            }

            var segments = new List<BudgetStageSegment>();
            at = 0;
            IReadOnlyList<StageReadout> rows = stages?.Stages;
            for (int i = 0; rows != null && i < rows.Count; i++)
            {
                if (!rows[i].IsPropulsive || !(rows[i].DeltaV > 0))
                {
                    continue;
                }

                segments.Add(new BudgetStageSegment(rows[i].Index, rows[i].DeltaV, at * unit, rows[i].DeltaV * unit));
                at += rows[i].DeltaV;
            }

            return new BudgetStrip(budget.Target.Name, true, budget.IsEstimate, budget.Required, budget.Available, legs, segments);
        }
    }
}
