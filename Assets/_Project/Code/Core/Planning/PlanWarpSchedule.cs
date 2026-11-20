using System.Collections.Generic;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The plan's <see cref="IWarpEventSchedule"/> (UX §3.6, §5.1 "auto-drop to ×1 at ignition − lead"; §13 "node time passes at
    /// warp: warp drops at the lead"): rails jumps stop at the active vehicle's next node ignition (t_n − t½ on the current
    /// stages, earlier nodes' Δv spent first) less <see cref="PlanningSettings.WarpArrivalLead"/>, and again at the ignition
    /// itself (a player who warps on after the drop never jumps over the burn's start). No prediction is needed: the
    /// half-Δv lead depends only on the Δv and the stages. Reference changes and the floors already stop jumps in the policy.
    /// </summary>
    public sealed class PlanWarpSchedule : IWarpEventSchedule
    {
        readonly UniverseState _universe;
        readonly INodeBurnCalculator _burns;
        readonly PlanningSettings _settings;
        readonly BurnStageSegment[] _segments = System.Array.Empty<BurnStageSegment>();

        public PlanWarpSchedule(UniverseState universe, INodeBurnCalculator burns, PlanningSettings settings)
        {
            _universe = universe;
            _burns = burns;
            _settings = settings;
        }

        public bool TryGetNextEvent(double after, out double time)
        {
            time = double.PositiveInfinity;
            if (!_universe.TryGetVehicle(_universe.ActiveVehicleId, out VehicleState vehicle) || vehicle.FlightPlan == null)
            {
                return false;
            }

            IReadOnlyList<ManoeuvreNode> nodes = vehicle.FlightPlan.Nodes;
            double now = _universe.Time;
            for (int i = 0; i < nodes.Count; i++)
            {
                ManoeuvreNode node = nodes[i];
                if (node.Time <= after)
                {
                    continue;
                }

                var conditions = new BurnConditions(1.0, double.PositiveInfinity, PlanBurns.DeltaVBefore(nodes, i, now), 0.0, double.PositiveInfinity);
                double lead = _burns.Estimate(vehicle.Id, node.DeltaVMagnitude, in conditions, _segments).IgnitionLead;
                double ignition = node.Time - lead;
                double stop = ignition - _settings.WarpArrivalLead;
                if (stop > after || ignition > after)
                {
                    // The arrival lead first; once past it, the ignition itself, so no rails jump carries the vehicle over the
                    // burn's start (EXEC lights in the first fixed step at the ignition).
                    time = stop > after ? stop : ignition;
                    return true;
                }
            }

            return false;
        }
    }
}
