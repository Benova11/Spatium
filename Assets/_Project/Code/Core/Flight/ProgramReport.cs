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
    /// <para>An EXEC burn says which measure it cut off on (<see cref="CutOff"/>). On <see cref="CutOffMeasure.Energy"/> (a long
    /// along-track burn: TLI, TEI) the burn stops on the planned orbital energy, so <see cref="EnergyResidual"/> (Value1) is the
    /// error of the cut-off itself, and <see cref="VectorResidual"/> (Value2) the deliberate difference from the planned vector — the
    /// finite burn's gravity turn the energy cut-off recovers (≈ 0.15 m/s on TLI), not an error. On
    /// <see cref="CutOffMeasure.Vector"/> the vector residual is the cut-off's error.</para>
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
            CutOff = CutOffMeasure.None;
        }

        ProgramReport(in ProgramReport report, CutOffMeasure cutOff)
        {
            Program = report.Program;
            NodeId = report.NodeId;
            Value1 = report.Value1;
            Value2 = report.Value2;
            Residual = report.Residual;
            CutOff = cutOff;
        }

        /// <summary>This report, saying the burn cut off on <paramref name="cutOff"/>.</summary>
        public ProgramReport WithCutOff(CutOffMeasure cutOff) => new ProgramReport(in this, cutOff);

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

        /// <summary>EXEC Completed: the measure the burn cut off on; <see cref="CutOffMeasure.None"/> otherwise.</summary>
        public CutOffMeasure CutOff { get; }

        /// <summary>EXEC Completed on the energy: the energy cut-off's own error, m/s along the burn (Value1); NaN otherwise.</summary>
        public double EnergyResidual => CutOff == CutOffMeasure.Energy ? Value1 : double.NaN;

        /// <summary>
        /// EXEC Completed: |Δv_node − Δv flown|, m/s (Value2) — the cut-off's error on a vector cut-off, the deliberate difference on an
        /// energy cut-off; NaN otherwise.
        /// </summary>
        public double VectorResidual => CutOff != CutOffMeasure.None ? Value2 : double.NaN;
    }
}
