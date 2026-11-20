using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>No sensed Δv yet (Core's <c>VehicleState.SensedDeltaV</c> is not on this branch): the burn shows the planned vector.</summary>
    public sealed class NullSensedDeltaVSource : ISensedDeltaVSource
    {
        public bool TryGetSensedDeltaV(VehicleId vehicle, out Vector3d sensed)
        {
            sensed = Vector3d.Zero;
            return false;
        }
    }
}
