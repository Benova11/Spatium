using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>No execution program: nothing is ever burning or done.</summary>
    public sealed class NullNodeExecutionStatus : INodeExecutionStatus
    {
        public NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId) => NodeExecutionPhase.None;

        public bool TryGetBurn(VehicleId vehicle, out BurnProgress burn)
        {
            burn = default;
            return false;
        }

        public bool TryGetRemainingDeltaV(VehicleId vehicle, out Math.Vector3d remaining, out double magnitude)
        {
            remaining = Math.Vector3d.Zero;
            magnitude = 0;
            return false;
        }
    }
}
