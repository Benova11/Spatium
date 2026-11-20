using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>No execution program: nothing is ever burning or done.</summary>
    public sealed class NullNodeExecutionStatus : INodeExecutionStatus
    {
        public NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId) => NodeExecutionPhase.None;
    }
}
