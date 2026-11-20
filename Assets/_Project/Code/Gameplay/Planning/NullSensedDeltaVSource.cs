using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>No sensed Δv (a Null Object for tests and tools): the burn shows the planned vector.</summary>
    public sealed class NullSensedDeltaVSource : ISensedDeltaVSource
    {
        public bool TryGetSensedDeltaV(VehicleId vehicle, out Vector3d sensed)
        {
            sensed = Vector3d.Zero;
            return false;
        }
    }
}
