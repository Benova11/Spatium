using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// What the execution program (EXEC, <c>Flight.NodeExecutionProgram</c>) reports about the plan's nodes: whether it is
    /// burning one or has finished it (feeding <see cref="INodeStateClassifier"/>'s BURNING/DONE, UX §3.5), and the burn it is
    /// flying (UX §12 "Burn"). <see cref="NullNodeExecutionStatus"/> where there is no program.
    /// </summary>
    public interface INodeExecutionStatus
    {
        /// <summary>The execution phase of node <paramref name="nodeId"/> of <paramref name="vehicle"/>'s plan.</summary>
        NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId);

        /// <summary>The burn EXEC is flying on <paramref name="vehicle"/>, from engagement to cut-off; false when EXEC is not engaged.</summary>
        bool TryGetBurn(VehicleId vehicle, out BurnProgress burn);
    }
}
