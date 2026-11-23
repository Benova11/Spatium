using Spatium.Core.Bodies;

namespace Spatium.Core.Flight
{
    /// <summary>How the ENTRY program flies the bank (UX §9.3; M5 brief §D): its guidance, the pilot's bank with the guidance's shown, or a spin.</summary>
    public enum EntryGuidanceMode
    {
        /// <summary>The predictor–corrector flies the bank (the default).</summary>
        Guided = 0,

        /// <summary>BANK MAN: the pilot's <see cref="ControlInput.BankAngle"/> is flown; the program keeps trim and damping and still computes the bank it would fly.</summary>
        Manual = 1,

        /// <summary>Ballistic fallback: the bank spun at a constant rate, the lift averaged out (brief §D "σ spun").</summary>
        Ballistic = 2,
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

        /// <summary>BALLISTIC: the spin's current bank, rad.</summary>
        public double SpinBank;

        /// <summary>PREP: the first checklist step not done.</summary>
        public EntryPrepStep PrepMissing;

        /// <summary>The predicted entry-interface time at engagement, s (NaN inside the interface).</summary>
        public double InterfaceTime;

        /// <summary>Predictor runs so far (the guidance's cost counter).</summary>
        public int Predictions;
    }
}
