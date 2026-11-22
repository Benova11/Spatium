using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one home of "can this vehicle point itself, and how fast?" (UX §6.2 "Programs unavailable - no attitude control";
    /// UX return-and-entry §4 orient time): reaction wheels, or an engine that gimbals and can still fire. The pointing programs ask it
    /// before they engage; EXEC's engage-by is built on <see cref="Turn"/>.
    /// </summary>
    public interface IAttitudeAuthority
    {
        /// <summary>True when <paramref name="vehicle"/> has some attitude control; false for an unknown vehicle.</summary>
        bool HasAuthority(VehicleId vehicle);

        /// <summary>
        /// How long <paramref name="vehicle"/> takes from its attitude and spin now to point its nose along <paramref name="direction"/>
        /// (BCI) and settle inside EXEC's ready gate, with the control it has now (coasting: no gimbal thrust). Deterministic, bounded cost.
        /// </summary>
        TurnEstimate Turn(VehicleId vehicle, Vector3d direction);
    }
}
