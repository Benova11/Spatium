using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One attitude mode's strategy: the attitude to hold now.</summary>
    public interface IAttitudeTarget
    {
        /// <summary>The attitude to hold (vehicle → inertial); false when the mode holds nothing (Free) or is undefined now.</summary>
        bool TryGetTarget(VehicleState vehicle, in ControlInput input, out QuaternionD target);
    }
}
