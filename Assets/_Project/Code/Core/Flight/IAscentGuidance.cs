using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A scripted ascent program (a strategy; later the flight computer's ascent program): from the vehicle's state and
    /// the parameters, the control input for this step. Stateless — everything it needs is read from the vehicle.
    /// </summary>
    public interface IAscentGuidance
    {
        /// <summary>The input to write for <paramref name="vehicle"/> this step (attitude hold direction, throttle, staging).</summary>
        ControlInput Guide(IVehicleReader vehicle, AscentParameters parameters);
    }
}
