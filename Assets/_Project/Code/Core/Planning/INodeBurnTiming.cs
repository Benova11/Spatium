using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The one home of a plan node's burn timing (S4 review finding 7: the rails schedule and "warp to next event" used to
    /// estimate it two ways): the burn estimate on the current stages (earlier future nodes' Δv spent first, full throttle, the
    /// burn's g-limit), the ignition t_n − t½, and the warp stop. EXEC lights at <see cref="IgnitionTime"/>;
    /// <see cref="PlanWarpSchedule"/> and <see cref="NextEventQuery"/> stop at <see cref="StopTime"/>.
    /// <para>The rule for a node already inside its lead window: it still caps warp — the stop is then the ignition itself
    /// (never before now), so re-requesting warp cannot run past an imminent ignition.</para>
    /// </summary>
    public interface INodeBurnTiming
    {
        /// <summary>The burn estimate of node <paramref name="nodeIndex"/> of <paramref name="vehicle"/>'s plan.</summary>
        BurnEstimate Estimate(VehicleId vehicle, int nodeIndex);

        /// <summary>t_n − t½ (brief §B), s.</summary>
        double IgnitionTime(VehicleId vehicle, int nodeIndex);

        /// <summary>The first warp stop for the node strictly after <paramref name="after"/>: the ignition less the arrival lead, else the ignition itself; NaN when both are past.</summary>
        double StopTime(VehicleId vehicle, int nodeIndex, double after);
    }
}
