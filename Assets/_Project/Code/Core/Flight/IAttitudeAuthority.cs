using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one question "can this vehicle point itself, and how fast?" (UX §6.2 "Programs unavailable - no attitude control"):
    /// control-torque modules (wheels, attitude thrusters), or an engine that gimbals and can still fire. The pointing programs ask
    /// it before they engage; the EXEC engage-by time asks how long a turn takes.
    /// </summary>
    public interface IAttitudeAuthority
    {
        /// <summary>True when <paramref name="vehicle"/> has some attitude control; false for an unknown vehicle.</summary>
        bool HasAuthority(VehicleId vehicle);

        /// <summary>
        /// The time, s, for <paramref name="vehicle"/> to turn its nose through <paramref name="angle"/> (rad) from rest and settle,
        /// with the authority it has now (in a coast: its control-torque modules; gimbals only while engines fire) and the
        /// engaged program's limits — the controller's own rule (<see cref="SlewProfile"/>). Infinite without authority.
        /// </summary>
        double OrientTime(VehicleId vehicle, double angle);
    }
}
