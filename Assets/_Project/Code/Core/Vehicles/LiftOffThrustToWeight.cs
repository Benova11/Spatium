namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one rule for a lift-off thrust-to-weight (rules §9; gate-4 S4): the first propulsive stage in firing order — its engines'
    /// thrust at the launch surface's ambient pressure, at full limited throttle — over the mass it lifts (everything attached when it
    /// lights) times the local gravity. The hall quotes it at its launch condition (<c>Assembly.DesignStagePerformance</c>: the reference
    /// surface pressure and gravity), a proof at the pad the vehicle stands on (<c>Proving.LaunchFacts</c>: the pad's own pressure and
    /// μ/r²) — the same rule on each one's pressure and gravity. Pure, allocation-free.
    /// </summary>
    public static class LiftOffThrustToWeight
    {
        /// <summary>
        /// The lift-off thrust-to-weight from the first <paramref name="count"/> of <paramref name="stages"/> — the vehicle's stage stack
        /// computed with every stage at the launch surface's ambient pressure (<see cref="IStageStack.Compute(VehicleState, IStageAmbient, StageSummary[])"/>) —
        /// under <paramref name="gravity"/> m/s². 0 when no stage is propulsive.
        /// </summary>
        public static double Of(StageSummary[] stages, int count, double gravity)
        {
            int first = -1;
            for (int k = 0; k < count; k++)
            {
                if (first < 0 || stages[k].Activation < stages[first].Activation)
                {
                    first = k;
                }
            }

            return first >= 0 && stages[first].MassAtIgnition > 0 && gravity > 0 ? stages[first].Thrust / (stages[first].MassAtIgnition * gravity) : 0;
        }
    }
}
