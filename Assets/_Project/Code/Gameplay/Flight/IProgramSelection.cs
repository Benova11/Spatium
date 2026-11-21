using System.Collections.Generic;
using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The PROG selector's choice (planning UX §6.1): the program <c>G</c> engages. The default follows the context (Core's
    /// <see cref="IFlightComputer.DefaultSelection"/>); the player's choice (<c>C</c>, or a pick from the list) holds until the context
    /// changes, then the default takes over again.
    /// </summary>
    public interface IProgramSelection
    {
        /// <summary>The selection given the context's default now (a new default drops the player's choice).</summary>
        FlightProgramId Current(FlightProgramId contextDefault);

        /// <summary>The player chose <paramref name="program"/> while the context's default was <paramref name="contextDefault"/>.</summary>
        void Choose(FlightProgramId program, FlightProgramId contextDefault);

        /// <summary>
        /// Steps the selection to the program after the current one in <paramref name="programs"/> (the PROG list's order), wrapping
        /// round (<c>C</c>).
        /// </summary>
        void Next(IReadOnlyList<FlightProgramId> programs, FlightProgramId contextDefault);
    }
}
