using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Along the orbit normal, r × v.</summary>
    public sealed class NormalDirection : IDirectionSource
    {
        public Vector3d Direction(VehicleState vehicle, in ControlInput input) =>
            Vector3d.Cross(vehicle.Position, vehicle.Velocity).Normalized;
    }
}
