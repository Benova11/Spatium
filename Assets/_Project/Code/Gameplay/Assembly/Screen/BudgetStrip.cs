using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The Δv budget strip (UX §8) laid out for drawing: the target's legs to scale on one row, the propulsive stages in
    /// firing order on the row under them, both as fractions of one scale (the larger of required and available), and the gap
    /// left short. Immutable.
    /// </summary>
    public sealed class BudgetStrip
    {
        public BudgetStrip(string targetName, bool hasTarget, bool isEstimate, double required, double available, IReadOnlyList<BudgetLegRow> legs,
            IReadOnlyList<BudgetStageSegment> stages)
        {
            TargetName = targetName ?? string.Empty;
            HasTarget = hasTarget;
            IsEstimate = isEstimate;
            Required = required;
            Available = available;
            Legs = legs ?? Array.Empty<BudgetLegRow>();
            Stages = stages ?? Array.Empty<BudgetStageSegment>();
        }

        /// <summary>No target, no strip.</summary>
        public static readonly BudgetStrip None = new BudgetStrip(string.Empty, false, false, 0, 0, null, null);

        public string TargetName { get; }

        /// <summary>False for the <c>None</c> target: no strip is drawn and nothing is measured.</summary>
        public bool HasTarget { get; }

        /// <summary>The leg values are estimates (the strip says <c>est.</c>).</summary>
        public bool IsEstimate { get; }

        /// <summary>Sum of the legs, m/s.</summary>
        public double Required { get; }

        /// <summary>Sum of the stages' Δv as configured, m/s.</summary>
        public double Available { get; }

        /// <summary>Available − required, m/s (negative: short).</summary>
        public double Margin => Available - Required;

        /// <summary>The amount short, m/s (0 when the vehicle reaches the target).</summary>
        public double Shortfall => Margin < 0 ? -Margin : 0;

        /// <summary>The strip's full length, m/s.</summary>
        public double Scale => Math.Max(Required, Available);

        /// <summary>Where the stages run out along the strip, 0..1 (the hatched gap runs from here to <see cref="RequiredEnd"/>).</summary>
        public double AvailableEnd => Scale > 0 ? Math.Min(1.0, Available / Scale) : 0;

        /// <summary>Where the legs end along the strip, 0..1.</summary>
        public double RequiredEnd => Scale > 0 ? Math.Min(1.0, Required / Scale) : 0;

        public IReadOnlyList<BudgetLegRow> Legs { get; }

        public IReadOnlyList<BudgetStageSegment> Stages { get; }
    }
}
