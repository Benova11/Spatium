namespace Spatium.Core.Flight
{
    /// <summary>
    /// The take-over rule as data (UX §4.3, §6.2 "Disengage", §7.5 "Take-over at any phase"): which pilot inputs disengage which
    /// program in which phase, and which pass to it instead. The engine side asks it for every flight input of a frame while a
    /// program runs; nothing else decides.
    /// </summary>
    public interface IProgramTakeoverRules
    {
        /// <summary>What <paramref name="input"/> does to <paramref name="program"/> in <paramref name="phase"/>.</summary>
        TakeoverResponse Response(FlightProgramId program, ProgramPhase phase, PilotInputKind input);
    }
}
