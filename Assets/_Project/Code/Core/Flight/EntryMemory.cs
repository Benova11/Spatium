using Spatium.Core.Bodies;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// How the ENTRY program flies the bank (UX §9.3; M5 brief §D; S5 T9 review A2): its guidance, the pilot's bank with the guidance's shown,
    /// a spin, or the constant-bank backup. Each id is a strategy in the entry mode table (<see cref="IEntryModeTable"/>).
    /// </summary>
    public enum EntryGuidanceMode
    {
        /// <summary>The predictor–corrector flies the bank (the default).</summary>
        Guided = 0,

        /// <summary>BANK MAN: the pilot's <see cref="ControlInput.BankAngle"/> is flown; the program keeps trim and damping and still computes the bank it would fly.</summary>
        Manual = 1,

        /// <summary>
        /// SPIN: a body-axis roll at <see cref="EntryGuidanceSettings.SpinRate"/>, the lift averaged out (brief §D "σ spun"). Honest: at lunar
        /// return a lift-free entry pulls ≈ 14.6 g, above the 12 g crew limit.
        /// </summary>
        Spin = 2,

        /// <summary>Was the spin's name before S5 T9; the same mode as <see cref="Spin"/>.</summary>
        [System.Obsolete("BALLISTIC is SPIN since S5 T9 (EntryGuidanceMode.Spin); the survivable fallback is Backup.")]
        Ballistic = Spin,

        /// <summary>
        /// BACKUP: the constant-bank EMS procedure (A2) — lift up until the air captures, then <see cref="EntryGuidanceSettings.NominalBank"/>, lift
        /// up above the g limit, lift down on a climb above <see cref="EntryGuidanceSettings.BackupSkipSpeed"/>. No target: survivable g.
        /// </summary>
        Backup = 3,
    }

    /// <summary>The ENTRY PREP checklist's steps (UX §8.1), in order; <see cref="None"/> when all are done.</summary>
    public enum EntryPrepStep
    {
        /// <summary>The checklist is complete.</summary>
        None = 0,

        /// <summary>A propulsive stage is still attached: the pilot jettisons it (the program never drops a stage).</summary>
        SeparateStage = 1,

        /// <summary>The heat shield is not yet into the flow at trim (the program turns it).</summary>
        ShieldForward = 2,

        /// <summary>The parachutes are not armed (the capsule's barometric switch arms itself once the shield is uncovered).</summary>
        ChutesArmed = 3,
    }

    /// <summary>
    /// The memory of ENTRY (<see cref="EntryProgram"/>), carried on the vehicle's <see cref="FlightProgramState.Entry"/> (saved). A plain value;
    /// <c>default</c> is "not run yet" (<see cref="Phase"/> None). Angles in rad (bank: 0 lift up, + right); distances m; times s.
    /// The read-outs the entry column shows (UX §9.2, §17 <c>entry.*</c>) are kept here, so <see cref="IEntryProgramReadouts"/> only reads.
    /// </summary>
    public struct EntryMemory
    {
        public ProgramPhase Phase;

        /// <summary>The mode flown this step (the pilot's choice, <see cref="ControlInput.EntryMode"/>).</summary>
        public EntryGuidanceMode Mode;

        /// <summary>The body entered.</summary>
        public BodyId Body;

        /// <summary>The target (body-fixed): the recovery target, else the nominal landing point at engagement.</summary>
        public double TargetLatitude, TargetLongitude;

        /// <summary>The corrector's bank magnitude σ₀ (the warm start of the next solve).</summary>
        public double BankMagnitude;

        /// <summary>The bank's side, +1 right, −1 left (reversals flip it).</summary>
        public int BankSign;

        /// <summary>The bank the guidance commands (flown in GUIDED; drawn as the triangle in MANUAL).</summary>
        public double BankCommand;

        /// <summary>The bank actually commanded to the vehicle this step (the pilot's in MANUAL, the spin's in BALLISTIC).</summary>
        public double FlownBank;

        /// <summary>The next predictor–corrector solve, s.</summary>
        public double NextSolve;

        /// <summary>Bank reversals so far.</summary>
        public int Reversals;

        /// <summary>True while the vehicle is rolling to a new bank side (the measured bank on the other side of lift-up from the command).</summary>
        public bool ReversalPending;

        /// <summary>Filtered estimates from the sensed aerodynamic acceleration: L/D and the ballistic coefficient m/(C_D·A), kg/m².</summary>
        public double LiftToDrag, BallisticCoefficient;

        /// <summary>When the drag first reached the capture level, s (NaN before).</summary>
        public double CaptureTime;

        /// <summary>Range to the target along the surface, m; the range the last prediction flies; their difference (+ long), m.</summary>
        public double RangeToGo, PredictedRange, RangeError;

        /// <summary>The target's distance off the ground track, m (+ right).</summary>
        public double Crossrange;

        /// <summary>The last prediction's peak sensed acceleration, m/s².</summary>
        public double PredictedPeakAcceleration;

        /// <summary>The last prediction's landing point (body-fixed).</summary>
        public double PredictedLatitude, PredictedLongitude;

        /// <summary>GUIDED's flown bank has caught the guidance's command and follows it (until another mode or phase rate-limits it again).</summary>
        public bool FollowingGuidance;

        /// <summary>Engaged inside the interface with no aim to keep: CAPTURE aims where the footprint's middle bank lands.</summary>
        public bool AimFromHere;

        /// <summary>PREP: the first checklist step not done.</summary>
        public EntryPrepStep PrepMissing;

        /// <summary>The predicted entry-interface time at engagement, s (NaN inside the interface).</summary>
        public double InterfaceTime;

        /// <summary>PREP: from this step to the predicted interface, s (the status's <c>EI in</c>; S5 T8: it showed the absolute time).</summary>
        public double InterfaceIn;

        /// <summary>Predictor runs so far (the guidance's cost counter).</summary>
        public int Predictions;

        /// <summary>
        /// The skip cue (UX §9.2 <c>entry.skip_predicted</c>; S5 T8): climbing, lift up from here would carry the capsule out through the
        /// interface. Set at each solve; false while descending.
        /// </summary>
        public bool SkipPredicted;

        /// <summary>Climbing, the bank flown now held would leave the air (UX §9.2's exit warning); with the exit's speed (m/s), angle (rad) and time from now (s).</summary>
        public bool ExitPredicted;

        public double ExitSpeed, ExitFlightPathAngle, ExitIn;

        /// <summary>From now to the next entry after the predicted exit (the coast back, <see cref="EntryExit"/>), s; NaN with no return.</summary>
        public double NextEntryIn;
    }
}
