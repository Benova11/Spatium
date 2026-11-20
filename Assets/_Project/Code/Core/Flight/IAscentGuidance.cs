using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A scripted ascent program (a strategy; later the flight computer's ascent program): from the vehicle's state and
    /// the parameters, the control input for this step. Stateless — everything it needs is read from the vehicle. Run once
    /// per fixed step inside the simulation by <see cref="GuidancePhase"/> for vehicles whose input engages it. The program
    /// disengages when its vehicle's part set changes through a structural break (not a commanded stage separation); that
    /// rule is <see cref="GuidancePhase"/>'s, so an implementation never sees a broken vehicle.
    /// </summary>
    public interface IAscentGuidance
    {
        /// <summary>The input for <paramref name="vehicle"/> this step (attitude hold direction, throttle, staging).</summary>
        ControlInput Guide(IVehicleReader vehicle, AscentParameters parameters);

        /// <summary>
        /// The one completion rule: the target orbit is reached (closed, periapsis within
        /// <see cref="AscentParameters.OrbitTolerance"/> of the target), the commanded throttle is 0 and the engines have
        /// actually stopped (no thrust: the spool-down is over, so the orbit is final).
        /// </summary>
        bool IsComplete(IVehicleReader vehicle, AscentParameters parameters);
    }
}
