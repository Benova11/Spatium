using Spatium.Core.Flight;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The PROGRAM block's take-over note (planning UX §4.3, §7.5): what the pilot's keys do to a running program in its phase, worded
    /// from Core's take-over rule (<see cref="IProgramTakeoverRules"/>) and its numbers, never restated here.
    /// </summary>
    public interface ITakeoverNotes
    {
        /// <summary>
        /// The note for <paramref name="program"/> in <paramref name="phase"/>; empty when the general rule (any flight key takes over) is
        /// all there is to say. The same string instance while the program and phase stay the same.
        /// </summary>
        string Note(FlightProgramId program, ProgramPhase phase);
    }
}
