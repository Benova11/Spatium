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

        /// <summary>The site target as it stands (redesignated through <see cref="IDescentCommands"/>), written into <paramref name="memory"/>.</summary>
        void FollowTarget(VehicleId vehicle, ref DescentMemory memory);
    }
}
