using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The latest commands for one vehicle, read by the Control phase at step time: the pilot's (written by the engine side) or,
    /// while a flight program flies, the program's (written by <see cref="GuidancePhase"/> each step). Rotation input (vehicle
    /// frame, +Z nose, +Y up, +X right): pitch +1 = nose up, yaw +1 = nose right, roll +1 = roll right (clockwise seen from
    /// behind). <c>default</c> is throttle 0, no rotation, <see cref="AttitudeMode.Free"/>, no request.
    /// <para>The flight computer (UX §6) is driven through counted requests, like staging: the engine side engages a program
    /// with <see cref="WithAscent"/>/<see cref="WithProgram"/> and takes over with <see cref="DisengagedByPilot"/> — each bumps
    /// <see cref="ProgramRequestCount"/>, and <see cref="GuidancePhase"/> acts on a request once. The engaged program and its
    /// memory are saved state on the vehicle (<see cref="FlightProgramState"/>), not here; the input carries only commands.</para>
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
            int stageRequestCount)
            : this(throttle, pitch, yaw, roll, attitudeMode, holdDirection, stageRequestCount, FlightProgramId.None, 0, null, 0, double.NaN, false)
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
            FlightProgramId programRequest,
            int programRequestCount,
            AscentParameters ascent,
            int descentTrimClicks,
            double shutdownTime,
            bool activeControl,
            GearCommand gear = GearCommand.None,
            double bankAngle = 0,
            ParachuteArming parachuteArming = ParachuteArming.None,
            int parachuteDeployRequestCount = 0,
            StageRequestSource stageSource = StageRequestSource.Pilot,
            EntryGuidanceMode entryMode = EntryGuidanceMode.Guided,
            double rollRate = 0,
            double deadBand = 0,
            DeployCommand wings = DeployCommand.None,
            DeployCommand antenna = DeployCommand.None,
            Vector3d rollReference = default)
        {
            RollReference = rollReference;
            DeadBand = deadBand > 0 ? deadBand : 0;
            Wings = wings;
            Antenna = antenna;
            EntryMode = entryMode;
            RollRate = rollRate;
            StageSource = stageSource;
            Gear = gear;
            BankAngle = bankAngle;
            ParachuteArming = parachuteArming;
            ParachuteDeployRequestCount = parachuteDeployRequestCount;
            Throttle = throttle;
            Pitch = pitch;
            Yaw = yaw;
            Roll = roll;
            AttitudeMode = attitudeMode;
            HoldDirection = holdDirection;
            StageRequestCount = stageRequestCount;
            ProgramRequest = programRequest;
            ProgramRequestCount = programRequestCount;
            Ascent = programRequest == FlightProgramId.Ascent ? ascent : null;
            DescentTrimClicks = descentTrimClicks;
            _shutdownTime = shutdownTime;
            HasShutdownTime = !double.IsNaN(shutdownTime);
            RequiresActiveControl = activeControl;
        }

        // Meaningful only with HasShutdownTime (an explicit flag: default(ControlInput) has none, and t = 0 is a valid cut-off time).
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
        /// How many times staging has been requested for this vehicle, counted from 0, so a press is never lost or repeated however
        /// frames and steps line up. What a request does is the staging rules' (<see cref="IStagingRules"/>): a program's activates
        /// one stage per step; a pilot's is consumed at once and may fire a staging pair, arm a confirm or be ignored in the lock-out.
        /// </summary>
        public int StageRequestCount { get; }

        /// <summary>
        /// Who sent the stage requests (<see cref="StageRequestSource"/>): the pilot's go through the staging rules, a program's (the
        /// ascent) fire as asked. Pilot by default.
        /// </summary>
        public StageRequestSource StageSource { get; }

        /// <summary>
        /// What the latest flight-computer request asks for: a program to engage, or <see cref="FlightProgramId.None"/> to take
        /// over (disengage). Acted on when <see cref="ProgramRequestCount"/> is past what the vehicle has consumed
        /// (<see cref="FlightProgramState.RequestsConsumed"/>).
        /// </summary>
        public FlightProgramId ProgramRequest { get; }

        /// <summary>How many flight-computer requests have been made for this vehicle, counted from 0.</summary>
        public int ProgramRequestCount { get; }

        /// <summary>The ascent's parameters, with a request to engage the ascent; null otherwise.</summary>
        public AscentParameters Ascent { get; }

        /// <summary>
        /// DESCENT's descent-rate trim clicks (the throttle keys in TERMINAL, UX §7.5), counted from 0: each click past
        /// <see cref="FlightProgramState.TrimClicksConsumed"/> moves the rate by <c>DescentSettings.RateTrimStep</c> (+ = slower).
        /// </summary>
        public int DescentTrimClicks { get; }

        /// <summary>True when this command ends the engines' thrust at <see cref="ShutdownTime"/> (set by <see cref="WithShutdownAt"/>).</summary>
        public bool HasShutdownTime { get; }

        /// <summary>
        /// The simulation time at which the engines are cut (s; meaningful with <see cref="HasShutdownTime"/>): inside the step
        /// they run until then; at or before the step's start the throttle counts as 0.
        /// </summary>
        public double ShutdownTime => _shutdownTime;

        /// <summary>
        /// True while an engaged program needs its attitude hold flown, not coasted: the rails handoff keeps the vehicle off rails
        /// (EXEC's ORIENT; DESCENT before PDI).
        /// </summary>
        public bool RequiresActiveControl { get; }

        /// <summary>A landing-gear command for this step (the DESCENT program's deploy; the pilot's U later); none by default.</summary>
        public GearCommand Gear { get; }

        /// <summary>
        /// The commanded bank angle σ for <see cref="Flight.AttitudeMode.Entry"/>, rad: the lift vector's roll about the air-relative
        /// velocity from lift-up, positive to the right (0 lift up, π lift down; M5 brief §C, UX §9.2). The pilot's and the ENTRY
        /// program's command alike.
        /// </summary>
        public double BankAngle { get; }

        /// <summary>The parachutes' arm switch this step (the capsule's barometric switch, UX §10.1 Alt+O): idempotent; none by default.</summary>
        public ParachuteArming ParachuteArming { get; }

        /// <summary>
        /// How many times "deploy the next parachute set" has been requested for this vehicle (UX §10.1 O), counted from 0 like
        /// <see cref="StageRequestCount"/>: each increase deploys one set (Core decides the outcome against its limits).
        /// </summary>
        public int ParachuteDeployRequestCount { get; }

        /// <summary>
        /// The ENTRY program's mode as the pilot sets it (UX §9.3: C switches GUIDED ↔ BANK MAN; the ballistic fallback): a state, not a
        /// request — the program flies it from the step it is seen. Guided by default.
        /// </summary>
        public EntryGuidanceMode EntryMode { get; }

        /// <summary>
        /// The commanded roll rate about the vehicle's own axis for <see cref="Flight.AttitudeMode.EntrySpin"/>, rad/s (+ right-handed
        /// about +Z): the ENTRY program's SPIN mode (S5 T9 review A2).
        /// </summary>
        public double RollRate { get; }

        /// <summary>
        /// The attitude hold's dead-band, rad (M6 brief §5; UX living-vehicle §4 AUTO / 0.5 / 0.1 TIGHT / 5.0 WIDE): 0 is AUTO — the
        /// settings' coasting value, or the pointing value while a flight program is engaged. A state, not a request: kept on the vehicle.
        /// </summary>
        public double DeadBand { get; }

        /// <summary>The solar wings' deploy / stow command this step (idempotent, like <see cref="Gear"/>); none by default.</summary>
        public DeployCommand Wings { get; }

        /// <summary>The high-gain antenna's deploy / stow command this step; none by default.</summary>
        public DeployCommand Antenna { get; }

        /// <summary>
        /// The roll of a pointing hold (<see cref="AttitudeMode.HoldDirection"/>): the vehicle's +X (the stock wings' booms) turned toward this
        /// direction square to the nose (BCI, unit; S6 T11; zero leaves the roll free (the shortest turn). A
        /// program's command sets it after <see cref="Commanded(double, AttitudeMode, Vector3d)"/>, which clears it.
        /// </summary>
        public Vector3d RollReference { get; }

        /// <summary>True when any rotation axis is commanded.</summary>
        public bool HasRotationInput => Pitch != 0 || Yaw != 0 || Roll != 0;

        /// <summary>This input with a request to engage the ascent with <paramref name="ascent"/> (to disengage, for null).</summary>
        public ControlInput WithAscent(AscentParameters ascent) =>
            Requesting(ascent != null ? FlightProgramId.Ascent : FlightProgramId.None, ascent);

        /// <summary>
        /// This input with a request to engage <paramref name="program"/> afresh — EXEC or DESCENT (the ascent needs its parameters:
        /// <see cref="WithAscent"/>; without them it refuses). <see cref="FlightProgramId.None"/> requests a take-over.
        /// </summary>
        public ControlInput WithProgram(FlightProgramId program) => Requesting(program, null);

        /// <summary>The pilot takes over (UX §4.3): a request to disengage; the command stays as it is.</summary>
        public ControlInput DisengagedByPilot() => Requesting(FlightProgramId.None, null);

        /// <summary>
        /// This (pilot's) input carrying the request counters already sent — <paramref name="programRequests"/> and
        /// <paramref name="trimClicks"/> — with no new request: a fresh input each frame must not look like one.
        /// </summary>
        public ControlInput WithRequestCounts(int programRequests, int trimClicks) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, FlightProgramId.None, programRequests, null,
                trimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>
        /// This input with another stage-request count, sent by the pilot (SPACE; in EXEC's STAGE it passes to the program, UX §4.3):
        /// the staging rules apply (<see cref="StagingRules"/>).
        /// </summary>
        public ControlInput WithStageRequestCount(int stageRequestCount) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, stageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageRequestSource.Pilot, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input with <paramref name="clicks"/> more descent-rate trim clicks (+ = slower descent).</summary>
        public ControlInput WithDescentRateTrim(int clicks) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks + clicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input cutting the engines at <paramref name="time"/> (s) — inside the coming step, or now.</summary>
        public ControlInput WithShutdownAt(double time) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, time, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>
        /// A program's command for this step (no rotation input, the pilot's requests and stage count kept): <paramref name="throttle"/>,
        /// <paramref name="mode"/> with <paramref name="direction"/> (BCI; the current hold direction when zero), no in-step shutdown.
        /// </summary>
        public ControlInput Commanded(double throttle, AttitudeMode mode, Vector3d direction) =>
            new ControlInput(throttle, 0, 0, 0, mode, direction.SqrMagnitude > 0 ? direction.Normalized : HoldDirection, StageRequestCount, ProgramRequest,
                ProgramRequestCount, Ascent, DescentTrimClicks, double.NaN, false, GearCommand.None, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna);

        /// <summary>
        /// The ascent's command: throttle, a held direction and its own stage-request count — a program's staging, exempt from the
        /// pilot's staging rules (<see cref="StageRequestSource.Program"/>).
        /// </summary>
        public ControlInput Commanded(double throttle, Vector3d direction, int stageRequestCount) =>
            Commanded(throttle, AttitudeMode.HoldDirection, direction).WithStageRequestCount(stageRequestCount).StagedByProgram();

        /// <summary>This command with its stage requests a flight program's own (<see cref="StageRequestSource.Program"/>: the staging rules' exemption).</summary>
        public ControlInput StagedByProgram() =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount,
                StageRequestSource.Program, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>
        /// This command flown with the attitude hold active: the vehicle stays off rails while the program needs its pointing
        /// controlled — on rails the attitude coasts torque-free (rules §11.3).
        /// </summary>
        public ControlInput HoldingActively() =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, true, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input commanding bank angle <paramref name="bank"/> (rad) for the entry attitude mode.</summary>
        public ControlInput WithBank(double bank) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, bank, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input commanding roll rate <paramref name="rate"/> (rad/s) for the entry spin mode.</summary>
        public ControlInput WithRollRate(double rate) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, rate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input with the parachute arm switch set to <paramref name="arming"/>.</summary>
        public ControlInput WithParachuteArming(ParachuteArming arming) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, arming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input with another parachute deploy-request count (each increase deploys the next set).</summary>
        public ControlInput WithParachuteDeployRequestCount(int count) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, count, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input with the ENTRY program's mode set to <paramref name="mode"/>.</summary>
        public ControlInput WithEntryMode(EntryGuidanceMode mode) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, mode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This command with the landing gear commanded to <paramref name="gear"/>.</summary>
        public ControlInput WithGear(GearCommand gear) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna, RollReference);

        /// <summary>This input with the hold's dead-band set to <paramref name="deadBand"/> rad (0: AUTO).</summary>
        public ControlInput WithDeadBand(double deadBand) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate,
                deadBand, Wings, Antenna, RollReference);

        /// <summary>This command with the hold's roll toward <paramref name="reference"/> (<see cref="RollReference"/>; zero: roll free).</summary>
        public ControlInput WithRollReference(Vector3d reference) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate,
                DeadBand, Wings, Antenna, reference);

        /// <summary>This input with the solar wings and the high-gain antenna commanded (<see cref="DeployCommand.None"/>: leave as they are).</summary>
        public ControlInput WithAppendages(DeployCommand wings, DeployCommand antenna) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ProgramRequest, ProgramRequestCount, Ascent,
                DescentTrimClicks, _shutdownTime, RequiresActiveControl, Gear, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate,
                DeadBand, wings, antenna, RollReference);

        ControlInput Requesting(FlightProgramId program, AscentParameters ascent) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, program, ProgramRequestCount + 1, ascent,
                DescentTrimClicks, double.NaN, false, GearCommand.None, BankAngle, ParachuteArming, ParachuteDeployRequestCount, StageSource, EntryMode, RollRate, DeadBand, Wings, Antenna);
    }
}
