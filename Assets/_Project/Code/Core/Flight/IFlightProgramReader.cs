namespace Spatium.Core.Flight
{
    /// <summary>A vehicle's <see cref="FlightProgramState"/>, read-only (the UI, the read models and the programs' status read it).</summary>
    public interface IFlightProgramReader
    {
        FlightProgramId Active { get; }
        bool Engaged { get; }
        PoweredGuidanceMemory Guidance { get; }
        NodeExecutionMemory Execution { get; }
        DescentMemory Descent { get; }
        ProgramOutcome Outcome { get; }
        ProgramReport Report { get; }
        ProgramRefusal Refusal { get; }
        int RequestsConsumed { get; }
    }
}
