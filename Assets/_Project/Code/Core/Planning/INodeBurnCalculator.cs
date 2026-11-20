using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Burn arithmetic for a node (brief §B "Formulas"; UX §3.4): walks the vehicle's stages in firing order, as
    /// <see cref="IStageStack"/> reports them, spending first the Δv of earlier nodes, then this node's. Per stage: constant
    /// thrust θF at v_e until the g-limit is reached (at m* = θF/a_max), then constant acceleration a_max
    /// (brief §A step 2); a <see cref="PlanningSettings.StagingGap"/> coast before each later stage. The ignition lead t½ is
    /// the time at which the cumulative Δv reaches half (gaps included). Stages that cannot fire are skipped. Δv available is
    /// the vacuum Δv left after the earlier nodes. Robbins' loss uses the whole burn time. Pure and allocation-free.
    /// </summary>
    public interface INodeBurnCalculator
    {
        /// <summary>
        /// The estimate for <paramref name="deltaV"/> on <paramref name="vehicle"/>'s current stages under
        /// <paramref name="conditions"/>; the per-stage split goes into <paramref name="segments"/> (as many as fit).
        /// </summary>
        BurnEstimate Estimate(VehicleId vehicle, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments);

        /// <summary>The same over given stages (<paramref name="stages"/>[0 .. <paramref name="stageCount"/>), firing order).</summary>
        BurnEstimate Estimate(StageSummary[] stages, int stageCount, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments);
    }
}
