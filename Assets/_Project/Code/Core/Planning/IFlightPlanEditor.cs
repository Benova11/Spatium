using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The plan commands (UX §3.1–3.2), each one edit to a vehicle's <see cref="FlightPlan"/> in simulation state, bumping its
    /// revision. Node times stay in order: a move stops at the present and one <see cref="PlanningSettings.MinimumNodeSeparation"/>
    /// short of a neighbour (<see cref="PlanEditResult.Clamped"/>). A node moved into a patch about another body keeps its
    /// inertial Δv vector and takes that body's basis (<see cref="PlanEditResult.Reanchored"/>, brief §B); within one body the
    /// components are kept. Works while paused. An add within <see cref="PlanningSettings.MinimumNodeSeparation"/> of a node is
    /// refused (<see cref="PlanEditOutcome.TooClose"/>); a move with no room between its neighbours changes nothing
    /// (<see cref="PlanEditOutcome.NoRoom"/>); every edit of a node EXEC is burning is refused (<see cref="PlanEditOutcome.Burning"/>).
    /// </summary>
    public interface IFlightPlanEditor
    {
        /// <summary>Adds a zero node at <paramref name="time"/> on the path left by the earlier nodes, anchored to the body owning it there.</summary>
        PlanEditResult Add(VehicleId vehicle, double time);

        /// <summary>Sets a node's (prograde, normal, radial) components, m/s (zeroing them is UX's [Reset]).</summary>
        PlanEditResult SetComponents(VehicleId vehicle, int nodeId, double prograde, double normal, double radial);

        /// <summary>Moves a node to <paramref name="time"/> (clamped between the present and its neighbours).</summary>
        PlanEditResult Move(VehicleId vehicle, int nodeId, double time);

        /// <summary>Moves a node by <paramref name="orbits"/> periods of the conic it sits on (±1 in the UX); refused on an open path.</summary>
        PlanEditResult ShiftOrbits(VehicleId vehicle, int nodeId, int orbits);

        /// <summary>Deletes a node.</summary>
        PlanEditResult Delete(VehicleId vehicle, int nodeId);

        /// <summary>Deletes every node (vehicle lost, UX §13).</summary>
        PlanEditResult Clear(VehicleId vehicle);
    }
}
