using System.Collections.Generic;

namespace Spatium.Core.Flight
{
    /// <summary>The one table of flight programs (OCP: a new program is a new entry; no switch on programs elsewhere).</summary>
    public interface IFlightProgramTable
    {
        /// <summary>The registered programs in registration order (the UI's PROG list).</summary>
        IReadOnlyList<IFlightProgram> Programs { get; }

        /// <summary>The program <paramref name="input"/> engages, if any.</summary>
        bool TryGetEngaged(in ControlInput input, out IFlightProgram program);

        /// <summary>The program with id <paramref name="id"/>, if registered.</summary>
        bool TryGet(FlightProgramId id, out IFlightProgram program);
    }
}
