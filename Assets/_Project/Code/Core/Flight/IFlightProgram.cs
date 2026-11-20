using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One of the flight computer's programs (ascent, node execution, descent): a strategy that flies a vehicle on which it is
    /// engaged (<see cref="FlightProgramState.Active"/> = <see cref="Id"/>), once per fixed step inside the simulation
    /// (<see cref="GuidancePhase"/>). It keeps no state: its memory is the vehicle's saved <see cref="FlightProgramState"/>.
    /// Programs are registered in one table (<see cref="IFlightProgramTable"/>); one program flies a vehicle at a time (the
    /// state names one).
    /// </summary>
    public interface IFlightProgram
    {
        /// <summary>The program's stable id.</summary>
        FlightProgramId Id { get; }

        /// <summary>Its phases in flying order (UX §6.1 phase row).</summary>
        IReadOnlyList<ProgramPhase> Phases { get; }

        /// <summary>
        /// Whether the program may engage on <paramref name="vehicle"/> now, with <paramref name="input"/> as it stands (the
        /// first failing engage condition, UX §6.2). <see cref="GuidancePhase"/> asks it on the program's first step and refuses
        /// on a failure; the UI asks it to grey the PROG list.
        /// </summary>
        ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input);

        /// <summary>The engaged program's status line on <paramref name="vehicle"/> (state, phase, numbers).</summary>
        ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program);

        /// <summary>
        /// One step (<paramref name="context"/>: its start time and length) on <paramref name="vehicle"/> with the pilot's
        /// <paramref name="input"/>: updates the memory in <paramref name="program"/> (or releases it with the outcome) and returns
        /// the command to fly this step.
        /// </summary>
        ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context);
    }
}
