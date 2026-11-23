using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer as the UI reads it (UX §6, §12 "Flight computer": <c>fc.programs[] {id, available, refusal}</c>,
    /// <c>fc.active {id, state, phase, phases[], status}</c>). Engaging and disengaging go through the input path
    /// (<see cref="ControlInput.WithProgram"/>, <see cref="ControlInput.WithAscent"/>, <see cref="ControlInput.DisengagedByPilot"/>);
    /// the take-over rule is <see cref="IProgramTakeoverRules"/>. Read-only, allocation-free.
    /// </summary>
    public interface IFlightComputer
    {
        /// <summary>The programs in the PROG list's order.</summary>
        IReadOnlyList<FlightProgramId> Programs { get; }

        /// <summary><paramref name="program"/>'s phases in order (the phase row); empty for an unknown id.</summary>
        IReadOnlyList<ProgramPhase> PhasesOf(FlightProgramId program);

        /// <summary>
        /// Whether <paramref name="program"/> may engage on <paramref name="vehicle"/> now (its first failing engage condition).
        /// The ascent is judged as engaged with its parameters.
        /// </summary>
        ProgramRefusal Availability(VehicleId vehicle, FlightProgramId program);

        /// <summary>The running program's status, or the last one's outcome or refusal; <see cref="ProgramStatus.Off"/> when none.</summary>
        ProgramStatus Status(VehicleId vehicle);

        /// <summary>
        /// The UX §6.1 default selection, re-evaluated while no program runs: a future node → EXEC; else ENTRY, DESCENT or ASCENT from a
        /// surface, the first available (S5 T4); else ASCENT.
        /// </summary>
        FlightProgramId DefaultSelection(VehicleId vehicle);
    }
}
