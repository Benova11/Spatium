using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The numbers that go with a program's <see cref="ProgramOutcome"/> (the advisory's values, UX §4.2 "residual", §7.6), an
    /// immutable value kept on <see cref="FlightProgramState.Report"/> once the program has let go. Meaning per outcome:
    /// EXEC Completed — <see cref="Value1"/> the cut-off measure left along the burn (m/s, signed: + short of the target, − beyond it),
    /// <see cref="Value2"/> the residual's magnitude (m/s; DONE at or under the done residual — the HUD's "residual"),
    /// <see cref="Residual"/> the residual as (P, N, R) m/s, <see cref="NodeId"/> the node; PropellantExhausted — Value1 the Δv still
    /// to go; FrameChanged — Value1 Δv_go along the burn; AttitudeLost — Value1 the error (rad); DESCENT — Value1 the Δv used from PDI
    /// (or from re-engaging) (m/s), Value2 the touchdown's distance from the site (m).
    /// </summary>
    public readonly struct ProgramReport
    {
        public ProgramReport(FlightProgramId program, int nodeId, double value1, double value2, Vector3d residual)
        {
            Program = program;
            NodeId = nodeId;
            Value1 = value1;
            Value2 = value2;
            Residual = residual;
        }

        /// <summary>A report with one number.</summary>
        public static ProgramReport Of(FlightProgramId program, double value1) => new ProgramReport(program, 0, value1, double.NaN, Vector3d.Zero);

        /// <summary>The program that reported.</summary>
        public FlightProgramId Program { get; }

        /// <summary>EXEC: the plan node it flew (0 for none).</summary>
        public int NodeId { get; }

        public double Value1 { get; }

        public double Value2 { get; }

        /// <summary>EXEC: the residual in the node's (prograde, normal, radial) basis, m/s (X = P, Y = N, Z = R).</summary>
        public Vector3d Residual { get; }
    }
}
