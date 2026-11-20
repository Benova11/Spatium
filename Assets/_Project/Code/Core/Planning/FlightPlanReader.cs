using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The reference <see cref="IFlightPlanReader"/>: reads the plan and target off each vehicle's state.</summary>
    public sealed class FlightPlanReader : IFlightPlanReader
    {
        readonly UniverseState _universe;

        public FlightPlanReader(UniverseState universe)
        {
            _universe = universe;
        }

        public FlightPlan PlanOf(VehicleId vehicle) =>
            _universe.TryGetVehicle(vehicle, out VehicleState state) && state.FlightPlan != null ? state.FlightPlan : FlightPlan.Empty;

        public PlanTarget TargetOf(VehicleId vehicle) =>
            _universe.TryGetVehicle(vehicle, out VehicleState state) ? state.Target : PlanTarget.None;
    }
}
