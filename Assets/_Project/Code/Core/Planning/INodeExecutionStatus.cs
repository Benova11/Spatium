using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The hook the execution program (EXEC, a later task) fills: whether it is burning or has finished a node. Until it
    /// exists, <see cref="NullNodeExecutionStatus"/> reports <see cref="NodeExecutionPhase.None"/> for every node.
    /// </summary>
    public interface INodeExecutionStatus
    {
        /// <summary>The execution phase of node <paramref name="nodeId"/> of <paramref name="vehicle"/>'s plan.</summary>
        NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId);
    }
}
