using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One attitude mode's strategy: the attitude to hold now (in full, or about one axis: <see cref="AttitudeCommand"/>).</summary>
    public interface IAttitudeTarget
    {
        /// <summary>The attitude to hold (vehicle → inertial, and how much of it); false when the mode holds nothing (Free) or is undefined now.</summary>
        bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command);
    }
}
