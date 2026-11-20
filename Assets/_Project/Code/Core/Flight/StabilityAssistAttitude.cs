using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Holds the attitude captured in <see cref="VehicleCommands.HoldAttitude"/>.</summary>
    public sealed class StabilityAssistAttitude : IAttitudeTarget
    {
        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out QuaternionD target)
        {
            target = vehicle.Commands.HoldAttitude;
            return true;
        }
    }
}
