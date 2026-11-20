using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The pilot's latest commands for one vehicle, written by the engine side, read by the Control phase at step time.
    /// Rotation input (vehicle frame, +Z nose, +Y up, +X right): pitch +1 = nose up, yaw +1 = nose right, roll +1 = roll
    /// right (clockwise seen from behind). <c>default</c> is throttle 0, no rotation, <see cref="AttitudeMode.Free"/>, no program.
    /// <para>The flight computer (UX §6): with <see cref="Program"/> set a program is engaged — one at a time, by construction
    /// (the input names one). <see cref="GuidancePhase"/> then replaces the input every step with the program's command,
    /// carrying the program and its memory on (<see cref="Guidance"/> for the ascent's powered guidance,
    /// <see cref="Execution"/> for EXEC, <see cref="Descent"/> for DESCENT), until it lets go — disengaged, with its
    /// <see cref="Outcome"/> and <see cref="Report"/> (or <see cref="Refusal"/>). The engine side engages with
    /// <see cref="WithAscent"/>/<see cref="WithProgram"/>, and takes over with <see cref="DisengagedByPilot"/>.</para>
    /// <para>A command may end the engines' thrust inside the step (<see cref="ShutdownTime"/>, brief §B "cut-off within the
    /// step"): Propulsion runs the engines for that part of the step only.</para>
    /// </summary>
    public readonly struct ControlInput
    {
        public ControlInput(
            double throttle,
            double pitch,
            double yaw,
            double roll,
            AttitudeMode attitudeMode,
            Vector3d holdDirection,
            int stageRequestCount,
            AscentParameters ascent = null)
            : this(throttle, pitch, yaw, roll, attitudeMode, holdDirection, stageRequestCount,
                ascent != null ? FlightProgramId.Ascent : FlightProgramId.None, ascent, NotStamped, ProgramOutcome.None, default, default,
                default, default, default, double.NaN)
        {
        }

        ControlInput(
            double throttle,
            double pitch,
            double yaw,
            double roll,
            AttitudeMode attitudeMode,
            Vector3d holdDirection,
            int stageRequestCount,
            FlightProgramId program,
            AscentParameters ascent,
            int breakStamp,
            ProgramOutcome outcome,
            in ProgramReport report,
            in ProgramRefusal refusal,
            in PoweredGuidanceMemory guidance,
            in NodeExecutionMemory execution,
            in DescentMemory descent,
            double shutdownTime,
            bool activeControl = false)
        {
            bool engaged = program != FlightProgramId.None;
            Program = program;
            Ascent = program == FlightProgramId.Ascent ? ascent : null;
            Guidance = program == FlightProgramId.Ascent ? guidance : default;
            Execution = program == FlightProgramId.Execute ? execution : default;
            Descent = program == FlightProgramId.Descent ? descent : default;
            Throttle = throttle;
            Pitch = pitch;
            Yaw = yaw;
            Roll = roll;
            AttitudeMode = attitudeMode;
            HoldDirection = holdDirection;
            StageRequestCount = stageRequestCount;
            // default(ControlInput) carries 0, which a program never runs with (no program); engaged inputs always come through
            // a constructor and start unstamped.
            BreakStamp = engaged ? breakStamp : NotStamped;
            Outcome = engaged ? ProgramOutcome.None : outcome;
            Report = engaged ? default : report;
            Refusal = engaged ? default : refusal;
            _shutdownTime = shutdownTime;
            RequiresActiveControl = engaged && activeControl;
        }

        /// <summary><see cref="BreakStamp"/> of a program the simulation has not run yet.</summary>
        public const int NotStamped = -1;

        // NaN = none; stored so that default(ControlInput) (0) also reads as none through HasShutdownTime's guard.
        readonly double _shutdownTime;

        /// <summary>Main throttle, 0..1.</summary>
        public double Throttle { get; }

        /// <summary>−1..1.</summary>
        public double Pitch { get; }

        /// <summary>−1..1.</summary>
        public double Yaw { get; }

        /// <summary>−1..1.</summary>
        public double Roll { get; }

        public AttitudeMode AttitudeMode { get; }

        /// <summary>Target direction (BCI) for <see cref="Flight.AttitudeMode.HoldDirection"/> and <see cref="Flight.AttitudeMode.Manoeuvre"/>.</summary>
        public Vector3d HoldDirection { get; }

        /// <summary>
        /// How many times staging has been requested for this vehicle, counted from 0. Each increase activates one stage
        /// (one per step), so a press is never lost or repeated however frames and steps line up.
        /// </summary>
        public int StageRequestCount { get; }

        /// <summary>The engaged program; <see cref="FlightProgramId.None"/> when the pilot flies.</summary>
        public FlightProgramId Program { get; }

        /// <summary>The engaged ascent program's parameters; null unless <see cref="Program"/> is the ascent.</summary>
        public AscentParameters Ascent { get; }

        /// <summary>True when the ascent program flies the vehicle.</summary>
        public bool AscentEngaged => Program == FlightProgramId.Ascent;

        /// <summary>True when any program flies the vehicle.</summary>
        public bool ProgramEngaged => Program != FlightProgramId.None;

        /// <summary>
        /// The vehicle's <c>VehicleState.StructuralBreaks</c> when the engaged program first ran (<see cref="NotStamped"/>
        /// until <see cref="GuidancePhase"/> has run it): the program disengages once the vehicle's count differs.
        /// </summary>
        public int BreakStamp { get; }

        /// <summary>
        /// Why the program last let go (completed, broke up, interrupted by the pilot …); <see cref="ProgramOutcome.None"/> while
        /// engaged and for an input the pilot wrote without a program.
        /// </summary>
        public ProgramOutcome Outcome { get; }

        /// <summary>The numbers that go with <see cref="Outcome"/> (residual, Δv used …).</summary>
        public ProgramReport Report { get; }

        /// <summary>Why the last engage was refused (<see cref="Outcome"/> <see cref="ProgramOutcome.Refused"/>).</summary>
        public ProgramRefusal Refusal { get; }

        /// <summary>The ascent's powered-guidance memory; <c>default</c> otherwise or before it has run.</summary>
        public PoweredGuidanceMemory Guidance { get; }

        /// <summary>EXEC's memory; <c>default</c> otherwise or before it has run.</summary>
        public NodeExecutionMemory Execution { get; }

        /// <summary>DESCENT's memory; <c>default</c> otherwise or before it has run.</summary>
        public DescentMemory Descent { get; }

        /// <summary>True when this command ends the engines' thrust at <see cref="ShutdownTime"/>.</summary>
        public bool HasShutdownTime => !double.IsNaN(_shutdownTime) && _shutdownTime != 0;

        /// <summary>
        /// The simulation time at which the engines are cut (s; meaningful with <see cref="HasShutdownTime"/>): inside the step
        /// they run until then (Propulsion scales the step's thrust and flow by the fraction run); at or before the step's start
        /// the throttle counts as 0.
        /// </summary>
        public double ShutdownTime => _shutdownTime;

        /// <summary>
        /// True while an engaged program needs its attitude hold flown, not coasted: the rails handoff keeps the vehicle off rails
        /// (<see cref="Simulation.IRailsHandoff"/>).
        /// </summary>
        public bool RequiresActiveControl { get; }

        /// <summary>True when any rotation axis is commanded.</summary>
        public bool HasRotationInput => Pitch != 0 || Yaw != 0 || Roll != 0;

        /// <summary>This input with the ascent program engaged with <paramref name="ascent"/> (or no program, for null), not yet run.</summary>
        public ControlInput WithAscent(AscentParameters ascent) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount,
                ascent != null ? FlightProgramId.Ascent : FlightProgramId.None, ascent, NotStamped, ProgramOutcome.None, default, default, default,
                default, default, double.NaN);

        /// <summary>
        /// This input with <paramref name="program"/> engaged afresh (memory empty, not yet run) — EXEC or DESCENT; the ascent needs
        /// its parameters (<see cref="WithAscent"/>; without them it refuses). <see cref="FlightProgramId.None"/> disengages.
        /// </summary>
        public ControlInput WithProgram(FlightProgramId program) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, program, Ascent, NotStamped,
                ProgramOutcome.None, default, default, default, default, default, double.NaN);

        /// <summary>The pilot takes over (UX §4.3): no program, outcome <see cref="ProgramOutcome.InterruptedByPilot"/>; the command stays as it was.</summary>
        public ControlInput DisengagedByPilot() => ProgramEngaged ? DisengagedBy(ProgramOutcome.InterruptedByPilot) : this;

        /// <summary>This input with another stage-request count, the program and its memory kept (SPACE in EXEC's STAGE, UX §4.3).</summary>
        public ControlInput WithStageRequestCount(int stageRequestCount) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, stageRequestCount, Program, Ascent, BreakStamp, Outcome,
                Report, Refusal, Guidance, Execution, Descent, _shutdownTime, RequiresActiveControl);

        /// <summary>
        /// This input with DESCENT's descent-rate trim moved by <paramref name="delta"/> m/s (+ = slower descent; the throttle keys in
        /// TERMINAL, UX §7.5), the program kept. No program, no change.
        /// </summary>
        public ControlInput WithDescentRateTrim(double delta)
        {
            if (Program != FlightProgramId.Descent)
            {
                return this;
            }

            DescentMemory descent = Descent;
            descent.RateTrim += delta;
            return WithDescent(in descent);
        }

        /// <summary>
        /// The engaged ascent's command for this step — throttle, a held direction, the stage-request count — carrying the
        /// program, its <paramref name="guidance"/> memory and the vehicle's <paramref name="structuralBreaks"/> count.
        /// </summary>
        internal ControlInput Commanded(double throttle, Vector3d direction, int stageRequestCount, in PoweredGuidanceMemory guidance, int structuralBreaks) =>
            new ControlInput(throttle, 0, 0, 0, AttitudeMode.HoldDirection, direction.Normalized, stageRequestCount, Program, Ascent, structuralBreaks,
                ProgramOutcome.None, default, default, in guidance, default, default, double.NaN);

        /// <summary>
        /// A program's command for this step (no rotation input; the program and its memory kept): <paramref name="throttle"/>,
        /// <paramref name="mode"/> with <paramref name="direction"/> (BCI) for the direction holds, no in-step shutdown.
        /// </summary>
        internal ControlInput Commanded(double throttle, AttitudeMode mode, Vector3d direction) =>
            new ControlInput(throttle, 0, 0, 0, mode, direction.SqrMagnitude > 0 ? direction.Normalized : HoldDirection, StageRequestCount, Program,
                Ascent, BreakStamp, ProgramOutcome.None, default, default, Guidance, Execution, Descent, double.NaN);

        /// <summary>This input cutting the engines at <paramref name="time"/> (s) — inside the coming step, or now.</summary>
        public ControlInput WithShutdownAt(double time) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, Program, Ascent, BreakStamp, Outcome,
                Report, Refusal, Guidance, Execution, Descent, time, RequiresActiveControl);

        /// <summary>
        /// This command flown with the attitude hold active: the vehicle stays off rails while the program needs its pointing
        /// controlled (EXEC's ORIENT; DESCENT before PDI) — on rails the attitude coasts torque-free (rules §11.3).
        /// </summary>
        internal ControlInput HoldingActively() =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, Program, Ascent, BreakStamp, Outcome,
                Report, Refusal, Guidance, Execution, Descent, _shutdownTime, true);

        /// <summary>This input carrying EXEC's <paramref name="execution"/> memory.</summary>
        internal ControlInput WithExecution(in NodeExecutionMemory execution) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, Program, Ascent, BreakStamp, Outcome,
                Report, Refusal, Guidance, execution, Descent, _shutdownTime, RequiresActiveControl);

        /// <summary>This input carrying DESCENT's <paramref name="descent"/> memory.</summary>
        internal ControlInput WithDescent(in DescentMemory descent) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, Program, Ascent, BreakStamp, Outcome,
                Report, Refusal, Guidance, Execution, descent, _shutdownTime, RequiresActiveControl);

        /// <summary>This input stamped with the vehicle's structural-break count (<see cref="GuidancePhase"/>, on a program's first run).</summary>
        internal ControlInput Stamped(int structuralBreaks) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, Program, Ascent, structuralBreaks, Outcome,
                Report, Refusal, Guidance, Execution, Descent, _shutdownTime, RequiresActiveControl);

        /// <summary>This input with the program disengaged by the simulation, for <paramref name="outcome"/>.</summary>
        internal ControlInput DisengagedBy(ProgramOutcome outcome) => DisengagedBy(outcome, new ProgramReport(Program, 0, double.NaN, double.NaN, Vector3d.Zero));

        /// <summary>This input with the program disengaged for <paramref name="outcome"/>, with <paramref name="report"/>'s numbers.</summary>
        internal ControlInput DisengagedBy(ProgramOutcome outcome, in ProgramReport report) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, FlightProgramId.None, null, NotStamped,
                outcome, report, default, default, default, default, _shutdownTime);

        /// <summary>This input with the program refused for <paramref name="refusal"/> (outcome <see cref="ProgramOutcome.Refused"/>).</summary>
        internal ControlInput RefusedBy(in ProgramRefusal refusal) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, FlightProgramId.None, null, NotStamped,
                ProgramOutcome.Refused, new ProgramReport(Program, 0, double.NaN, double.NaN, Vector3d.Zero), refusal, default, default, default,
                double.NaN);
    }
}
