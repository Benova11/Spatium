using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's first step and its site (<see cref="DescentEngagement"/>): the memory it starts from — body, site, approach
    /// direction and the phase to enter from the state — and the redesignated site followed each step after.
    /// </summary>
    public interface IDescentEngagement
    {
        /// <summary>The memory DESCENT starts from on <paramref name="vehicle"/> at <paramref name="now"/>, with the phase to enter set.</summary>
        DescentMemory Start(IVehicleReader vehicle, double now);

        /// <summary>
        /// The phase DESCENT enters on <paramref name="vehicle"/> now (the one home of the entry rule; the engage check asks it): radar
        /// altitude under the low gate's height TERMINAL, under the high gate's APPROACH, else ARMED.
        /// </summary>
        ProgramPhase EntryPhase(IVehicleReader vehicle);

        /// <summary>
        /// The ground the vehicle needs to kill its horizontal surface speed at the approach's tilt limit, v_h²/(2·g·tan θ_max), m (the one
        /// home of the rule: the stopping point below the high gate, and the APPROACH re-engage check).
        /// </summary>
        double StoppingDistance(IVehicleReader vehicle, double now);

        /// <summary>The site target as it stands (redesignated through <see cref="IDescentCommands"/>), written into <paramref name="memory"/>.</summary>
        void FollowTarget(VehicleId vehicle, ref DescentMemory memory);
    }
}
