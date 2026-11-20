using System;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The reference <see cref="INodeBurnTiming"/> over <see cref="INodeBurnCalculator"/> (the rule is on the interface).</summary>
    public sealed class NodeBurnTiming : INodeBurnTiming
    {
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly INodeBurnCalculator _burns;
        readonly PlanningSettings _settings;
        readonly double _accelerationLimit;

        /// <param name="accelerationLimit">The burn's g-limit (EXEC's <c>NodeExecutionSettings.MaxAcceleration</c>), m/s².</param>
        public NodeBurnTiming(IUniverseReader universe, IFlightPlanReader plans, INodeBurnCalculator burns, PlanningSettings settings, double accelerationLimit)
        {
            if (!(accelerationLimit > 0)) throw new ArgumentOutOfRangeException(nameof(accelerationLimit));
            _universe = universe;
            _plans = plans;
            _burns = burns;
            _settings = settings;
            _accelerationLimit = accelerationLimit;
        }

        public BurnEstimate Estimate(VehicleId vehicle, int nodeIndex)
        {
            FlightPlan plan = _plans.PlanOf(vehicle);
            if (nodeIndex < 0 || nodeIndex >= plan.Count)
            {
                return default;
            }

            var conditions = new BurnConditions(1.0, _accelerationLimit, PlanBurns.DeltaVBefore(plan.Nodes, nodeIndex, _universe.Time), 0.0, double.PositiveInfinity);
            return _burns.Estimate(vehicle, plan.Nodes[nodeIndex].DeltaVMagnitude, in conditions, Array.Empty<BurnStageSegment>());
        }

        public double IgnitionTime(VehicleId vehicle, int nodeIndex)
        {
            FlightPlan plan = _plans.PlanOf(vehicle);
            return nodeIndex >= 0 && nodeIndex < plan.Count ? plan.Nodes[nodeIndex].Time - Estimate(vehicle, nodeIndex).IgnitionLead : double.NaN;
        }

        public double StopTime(VehicleId vehicle, int nodeIndex, double after)
        {
            double ignition = IgnitionTime(vehicle, nodeIndex);
            double arrival = ignition - _settings.WarpArrivalLead;
            return arrival > after ? arrival : ignition > after ? ignition : double.NaN;
        }
    }
}
