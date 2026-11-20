using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Holds nothing.</summary>
    public sealed class FreeAttitude : IAttitudeTarget
    {
        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out QuaternionD target)
        {
            target = vehicle.Attitude;
            return false;
        }
    }
}
