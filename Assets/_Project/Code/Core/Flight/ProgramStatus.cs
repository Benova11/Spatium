namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer as the PROGRAM block reads it (UX §12 <c>fc.active</c>: id, state, phase, status {kind, values}), an
    /// immutable value. When no program runs, <see cref="Program"/> is the last one that ran (or None), with its
    /// <see cref="Outcome"/>/<see cref="Report"/> or <see cref="Refusal"/>.
    /// </summary>
    public readonly struct ProgramStatus
    {
        public ProgramStatus(FlightProgramId program, ProgramState state, ProgramPhase phase, ProgramStatusKind kind, double value1, double value2,
            double value3, int index, ProgramOutcome outcome, ProgramReport report, ProgramRefusal refusal)
        {
            Program = program;
            State = state;
            Phase = phase;
            Kind = kind;
            Value1 = value1;
            Value2 = value2;
            Value3 = value3;
            Index = index;
            Outcome = outcome;
            Report = report;
            Refusal = refusal;
        }

        /// <summary>Nothing engaged, nothing reported.</summary>
        public static ProgramStatus Off => new ProgramStatus(FlightProgramId.None, ProgramState.Off, ProgramPhase.None, ProgramStatusKind.None,
            double.NaN, double.NaN, double.NaN, -1, ProgramOutcome.None, default, ProgramRefusal.None);

        /// <summary>A running program's status line.</summary>
        public static ProgramStatus Running(FlightProgramId program, ProgramState state, ProgramPhase phase, ProgramStatusKind kind,
            double value1, double value2, double value3, int index) =>
            new ProgramStatus(program, state, phase, kind, value1, value2, value3, index, ProgramOutcome.None, default, ProgramRefusal.None);

        public FlightProgramId Program { get; }

        /// <summary>The one home of "a program is running": armed, active or holding (not off, done or refused).</summary>
        public bool IsRunning => State == ProgramState.Armed || State == ProgramState.Active || State == ProgramState.Hold;

        /// <summary><paramref name="program"/> is the one running.</summary>
        public bool IsEngaged(FlightProgramId program) => IsRunning && Program == program;
        public ProgramState State { get; }
        public ProgramPhase Phase { get; }
        public ProgramStatusKind Kind { get; }
        public double Value1 { get; }
        public double Value2 { get; }
        public double Value3 { get; }

        /// <summary>A stage activation or node index, per kind; −1 when unused.</summary>
        public int Index { get; }

        /// <summary>How the last run ended (state Done, or Off after a take-over); None while running.</summary>
        public ProgramOutcome Outcome { get; }

        public ProgramReport Report { get; }

        /// <summary>Why the last engage was refused (state <see cref="ProgramState.Refused"/>).</summary>
        public ProgramRefusal Refusal { get; }

        public override string ToString() => $"{Program} {State} {Phase} {Kind}({Value1:G5}, {Value2:G5}, {Value3:G5}) {Outcome}";
    }
}
