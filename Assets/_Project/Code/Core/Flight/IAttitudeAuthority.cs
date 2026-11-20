using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one question "can this vehicle point itself?" (UX §6.2 "Programs unavailable - no attitude control"): reaction wheels,
    /// or an engine that gimbals and can still fire. The pointing programs ask it before they engage.
    /// </summary>
    public interface IAttitudeAuthority
    {
        /// <summary>True when <paramref name="vehicle"/> has some attitude control; false for an unknown vehicle.</summary>
        bool HasAuthority(VehicleId vehicle);
    }
}
