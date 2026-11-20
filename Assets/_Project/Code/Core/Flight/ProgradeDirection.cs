using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Along the BCI velocity.</summary>
    public sealed class ProgradeDirection : IDirectionSource
    {
        public Vector3d Direction(VehicleState vehicle, in ControlInput input) => vehicle.Velocity.Normalized;
    }
}
