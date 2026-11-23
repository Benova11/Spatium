namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's state on one vehicle (<c>VehicleState.Program</c>; <b>saved</b>, rules §9/§11.1): the engaged
    /// program and its memory, the last run's outcome, and the pilot requests already acted on. Programs keep no state of their
    /// own; <see cref="GuidancePhase"/> runs the engaged one on this every step and writes its command to the input buffer
    /// (the command is derived: rebuilt by the first step after a load). A save needs every field; a vehicle that splits off
    /// starts with a fresh one (nothing engaged).
    /// <para><b>What a save mapper must carry</b> (S4 T11; the save itself is not built yet) — on this state:</para>
    /// <list type="bullet">
    /// <item><see cref="Active"/>, <see cref="Ascent"/> (the parameters record), <see cref="BreakStamp"/>.</item>
    /// <item>All of <see cref="PoweredGuidanceMemory"/> (<see cref="Guidance"/>: status, mode, plane, v_go, r_grav, r_bias, r_d, t_go,
    /// cycle time, λ, λ̇, λ time, sensed at cycle, HasConverged, converged/growing cycles, converging since, stage index, short since,
    /// IsShort).</item>
    /// <item>All of <see cref="NodeExecutionMemory"/> (<see cref="Execution"/>), including <c>SensedAtIgnition</c>, <c>ThrottleOpenedAt</c>,
    /// <c>CutOffTime</c>, <c>DryStage</c>, <c>Remaining</c>, the node basis, μ, planned energy, the energy cut-off choice.</item>
    /// <item>All of <see cref="DescentMemory"/> (<see cref="Descent"/>), including <c>Downrange</c>, <c>ApproachSiteLatitude/Longitude</c>,
    /// <c>PdiTime</c>/<c>PdiCheckedAt</c>, <c>SaturatedSince</c>, <c>SensedAtPdi</c>, <c>SensedLast</c>, <c>DeltaVUsed</c>,
    /// <c>RateTrim</c>, <c>ContactTime</c>/<c>SinkAtContact</c>, the step counters (<c>BrakingSteps</c>, <c>SaturatedSteps</c>,
    /// <c>DivergedSteps</c>).</item>
    /// <item>All of <see cref="SurfaceAscentMemory"/> (<see cref="SurfaceAscent"/>) and of <see cref="EntryMemory"/> (<see cref="Entry"/>; S5 T4).</item>
    /// <item><see cref="RequestsConsumed"/>, <see cref="TrimClicksConsumed"/> (the engine side reseeds its counters from them),
    /// <see cref="Outcome"/>, <see cref="Report"/>, <see cref="Refusal"/>.</item>
    /// </list>
    /// <para>Alongside, on <c>VehicleState</c>: <c>SensedDeltaV</c>, <c>TouchdownState</c> (in progress and the last report),
    /// <c>LastStageRequestCount</c>, the staging rules' <c>Staging</c> (<see cref="StagingState"/>: <c>LockoutUntil</c>, <c>LockoutStage</c>,
    /// <c>ConfirmActivation</c>, <c>ConfirmUntil</c>, <c>PairActivation</c>, <c>ReleaseActivation</c>, <c>IgnoredAt</c>), the stage list's
    /// authored <c>StageRoles</c>, the <c>Target</c> (with a redesignated site), the flight plan with its node ids (and the next id),
    /// and the node burn record (<c>BurnRecord</c>). Derived, not saved: <c>CoastAnchor</c> (re-anchored on the first coast) and
    /// <c>GroundContact</c> (the Contact phase rebuilds it), and the command in the input buffer.</para>
    /// </summary>
    public sealed class FlightProgramState : IFlightProgramReader
    {
        /// <summary><see cref="BreakStamp"/> of a program the simulation has not run yet.</summary>
        public const int NotStamped = -1;

        /// <summary>The engaged program; <see cref="FlightProgramId.None"/> when the pilot flies.</summary>
        public FlightProgramId Active { get; set; }

        /// <summary>The ascent's parameters while it is engaged (from the engage request); null otherwise.</summary>
        public AscentParameters Ascent { get; set; }

        /// <summary>The vehicle's structural-break count when the engaged program first ran; it lets go once that changes.</summary>
        public int BreakStamp { get; set; } = NotStamped;

        /// <summary>The ascent's powered-guidance memory.</summary>
        public PoweredGuidanceMemory Guidance { get; set; }

        /// <summary>EXEC's memory (phase, node, burn vector, sensed Δv at ignition …).</summary>
        public NodeExecutionMemory Execution { get; set; }

        /// <summary>DESCENT's memory (phase, site, gates, trim …).</summary>
        public DescentMemory Descent { get; set; }

        /// <summary>ASCENT-from-a-surface's memory (phase, plane, lift-off staging needs …); its guidance solution is <see cref="Guidance"/>.</summary>
        public SurfaceAscentMemory SurfaceAscent { get; set; }

        /// <summary>ENTRY's memory (phase, mode, target, bank solution, estimates …).</summary>
        public EntryMemory Entry { get; set; }

        /// <summary>
        /// The aim of the last ENTRY run in this pass through the air (S5 T9, review C6): kept across a take-over (engage and release do not
        /// clear it), so a re-engage inside the interface flies to the same point; cleared when ENTRY completes or skips out.
        /// </summary>
        public EntryAim LastEntryAim { get; set; }

        /// <summary>The last <see cref="ControlInput.ProgramRequestCount"/> acted on (engage / disengage requests are counted, never lost or repeated).</summary>
        public int RequestsConsumed { get; set; }

        /// <summary>The last <see cref="ControlInput.DescentTrimClicks"/> acted on.</summary>
        public int TrimClicksConsumed { get; set; }

        /// <summary>How the last run ended; <see cref="ProgramOutcome.None"/> while engaged or never run.</summary>
        public ProgramOutcome Outcome { get; set; }

        /// <summary>The last run's numbers (residual, Δv used …).</summary>
        public ProgramReport Report { get; set; }

        /// <summary>Why the last engage was refused.</summary>
        public ProgramRefusal Refusal { get; set; }

        /// <summary>
        /// The attitude limits the engaged program flies with: the ascent's (<see cref="AscentParameters.AttitudeLimits"/>, a
        /// launcher's) while it is engaged; otherwise <see cref="Flight.AttitudeLimits.None"/> (the vehicle's authority only).
        /// </summary>
        public AttitudeLimits AttitudeLimits => Ascent?.AttitudeLimits ?? AttitudeLimits.None;

        /// <summary>True while a program flies the vehicle.</summary>
        public bool Engaged => Active != FlightProgramId.None;

        /// <summary>Engages <paramref name="program"/> afresh (memory cleared, not yet run).</summary>
        public void Engage(FlightProgramId program, AscentParameters ascent)
        {
            Active = program;
            Ascent = program == FlightProgramId.Ascent ? ascent : null;
            BreakStamp = NotStamped;
            Guidance = default;
            Execution = default;
            Descent = default;
            SurfaceAscent = default;
            Entry = default;
            Outcome = ProgramOutcome.None;
            Report = default;
            Refusal = default;
        }

        /// <summary>The engaged program lets go for <paramref name="outcome"/>, with <paramref name="report"/>'s numbers.</summary>
        public void Release(ProgramOutcome outcome, in ProgramReport report)
        {
            Report = new ProgramReport(Active, report.NodeId, report.Value1, report.Value2, report.Residual).WithCutOff(report.CutOff);
            Active = FlightProgramId.None;
            Ascent = null;
            BreakStamp = NotStamped;
            Guidance = default;
            Execution = default;
            Descent = default;
            SurfaceAscent = default;
            Entry = default;
            Outcome = outcome;
            Refusal = default;
        }

        /// <summary>The engaged program lets go for <paramref name="outcome"/> with no numbers.</summary>
        public void Release(ProgramOutcome outcome) => Release(outcome, default);

        /// <summary>The engage was refused for <paramref name="refusal"/>.</summary>
        public void Refuse(in ProgramRefusal refusal)
        {
            Release(ProgramOutcome.Refused);
            Refusal = refusal;
        }
    }
}
