using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The staged figures of a design (<see cref="IDesignStagePerformance"/>): one <see cref="StageReadout"/> per activation
    /// and the totals the top of the engineering column shows. Empty (all 0) without a connected vehicle.
    /// </summary>
    public sealed class StagePerformance
    {
        public StagePerformance(IReadOnlyList<StageReadout> stages, IReadOnlyList<int> unstaged, double massWet, double massDry,
            double deltaVAsConfigured, double deltaVVacuum, double liftOffTwr, int liftOffStage, IReadOnlyList<int> enginesWithoutPropellant)
        {
            EnginesWithoutPropellant = enginesWithoutPropellant ?? Array.Empty<int>();
            Stages = stages ?? Array.Empty<StageReadout>();
            Unstaged = unstaged ?? Array.Empty<int>();
            MassWet = massWet;
            MassDry = massDry;
            DeltaVAsConfigured = deltaVAsConfigured;
            DeltaVVacuum = deltaVVacuum;
            LiftOffTwr = liftOffTwr;
            LiftOffStage = liftOffStage;
        }

        public static readonly StagePerformance Empty = new StagePerformance(null, null, 0, 0, 0, 0, 0, -1, null);

        /// <summary>One per activation, S1 first.</summary>
        public IReadOnlyList<StageReadout> Stages { get; }
        /// <summary>Connected activatable parts in no stage (the unstaged tray), by instance id.</summary>
        public IReadOnlyList<int> Unstaged { get; }
        /// <summary>Connected vehicle mass with tanks as loaded, kg.</summary>
        public double MassWet { get; }
        /// <summary>Connected vehicle mass with every tank empty, kg.</summary>
        public double MassDry { get; }
        /// <summary>Sum of the propulsive stages' Δv under their conditions, m/s.</summary>
        public double DeltaVAsConfigured { get; }
        /// <summary>Sum of the propulsive stages' vacuum Δv, m/s.</summary>
        public double DeltaVVacuum { get; }
        /// <summary>
        /// TWR of the first propulsive stage at the launch body's surface (its lit engines at surface pressure over lift-off
        /// mass × surface gravity); 0 without one.
        /// </summary>
        public double LiftOffTwr { get; }
        /// <summary>Connected engines whose section holds none of one of their propellants (they can never burn), by instance id.</summary>
        public IReadOnlyList<int> EnginesWithoutPropellant { get; }
        /// <summary>Index of the first propulsive stage (the one burning at lift-off); −1 without one.</summary>
        public int LiftOffStage { get; }
    }
}
