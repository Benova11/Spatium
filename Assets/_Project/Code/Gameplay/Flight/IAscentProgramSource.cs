using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The session's ascent program as Core flies it: the defaults of <see cref="FlightControlSettings"/> with the session
    /// vehicle's own values (<see cref="VehicleAscentProgram"/>) over them. Built once per session.
    /// </summary>
    public interface IAscentProgramSource
    {
        /// <summary>The program engaging the ascent hands to the simulation.</summary>
        AscentParameters Program { get; }
    }
}
