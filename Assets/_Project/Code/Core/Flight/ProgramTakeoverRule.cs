namespace Spatium.Core.Flight
{
    /// <summary>One exception to "any flight key disengages": in <see cref="Phase"/> of <see cref="Program"/>, <see cref="Input"/> goes to the program.</summary>
    public readonly struct ProgramTakeoverRule
    {
        public ProgramTakeoverRule(FlightProgramId program, ProgramPhase phase, PilotInputKind input)
        {
            Program = program;
            Phase = phase;
            Input = input;
        }

        public FlightProgramId Program { get; }
        public ProgramPhase Phase { get; }
        public PilotInputKind Input { get; }
    }
}
