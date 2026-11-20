using System.Collections.Generic;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The plan's <see cref="IWarpEventSchedule"/> (UX §3.6, §5.1 "auto-drop to ×1 at ignition − lead"; §13 "node time passes at
    /// warp: warp drops at the lead"): rails jumps stop at the active vehicle's next node's warp stop
    /// (<see cref="INodeBurnTiming.StopTime"/>: the ignition less <see cref="PlanningSettings.WarpArrivalLead"/>, then the ignition
    /// itself, so a player who warps on inside the lead window never jumps over the burn's start). No prediction is needed: the
    /// half-Δv lead depends only on the Δv and the stages. Reference changes and the floors already stop jumps in the policy.
    /// </summary>
    public sealed class PlanWarpSchedule : IWarpEventSchedule
    {
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly INodeBurnTiming _timing;

        public PlanWarpSchedule(IUniverseReader universe, IFlightPlanReader plans, INodeBurnTiming timing)
        {
            _universe = universe;
            _plans = plans;
            _timing = timing;
        }

        public bool TryGetNextEvent(double after, out double time)
        {
            time = double.PositiveInfinity;
            if (!_universe.TryGetActiveVehicle(out Vehicles.IVehicleReader vehicle))
            {
                return false;
            }

            IReadOnlyList<ManoeuvreNode> nodes = _plans.PlanOf(vehicle.Id).Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Time <= after)
                {
                    continue;
                }

                double stop = _timing.StopTime(vehicle.Id, i, after);
                if (!double.IsNaN(stop))
                {
                    time = stop;
                    return true;
                }
            }

            return false;
        }
    }
}
