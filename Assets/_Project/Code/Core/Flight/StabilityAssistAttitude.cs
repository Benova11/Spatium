using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Holds the attitude captured in <see cref="VehicleCommands.HoldAttitude"/>.</summary>
    public sealed class StabilityAssistAttitude : IAttitudeTarget
    {
        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command)
        {
            command = AttitudeCommand.Hold(vehicle.Commands.HoldAttitude);
            return true;
        }
    }
}
