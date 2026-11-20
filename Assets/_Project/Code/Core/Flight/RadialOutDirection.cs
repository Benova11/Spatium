using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>In the orbit plane, perpendicular to velocity, away from the body: prograde × normal.</summary>
    public sealed class RadialOutDirection : IDirectionSource
    {
        public Vector3d Direction(VehicleState vehicle, in ControlInput input)
        {
            Vector3d prograde = vehicle.Velocity.Normalized;
            Vector3d normal = Vector3d.Cross(vehicle.Position, vehicle.Velocity).Normalized;
            return Vector3d.Cross(prograde, normal).Normalized;
        }
    }
}
