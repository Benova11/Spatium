namespace Spatium.Company.Flight
{
    /// <summary>The trimmed ascent program of a proof, as plain settings (SI) — what <c>ProofProgram</c> stores.</summary>
    public sealed class ProofProgramSettings
    {
        public static readonly ProofProgramSettings None = new ProofProgramSettings(0, 0, 0, 0, 0, 0);

        public ProofProgramSettings(double pitchOverSpeedMs, double pitchKickRad, double maxDynamicPressurePa, double targetAltitudeM, double launchAzimuthRad,
            double trimPayloadKg)
        {
            PitchOverSpeedMs = pitchOverSpeedMs;
            PitchKickRad = pitchKickRad;
            MaxDynamicPressurePa = maxDynamicPressurePa;
            TargetAltitudeM = targetAltitudeM;
            LaunchAzimuthRad = launchAzimuthRad;
            TrimPayloadKg = trimPayloadKg;
        }

        public double PitchOverSpeedMs { get; }
        public double PitchKickRad { get; }
        public double MaxDynamicPressurePa { get; }
        public double TargetAltitudeM { get; }
        public double LaunchAzimuthRad { get; }
        public double TrimPayloadKg { get; }
    }

    /// <summary>What a proof found, as a kind (gate-4 S8): the words are the screens' — nothing here is a sentence.</summary>
    public enum ProofVerdictKind
    {
        /// <summary>No kind was recorded (a record from a save made before verdicts had kinds: its words are in <c>DesignProof.Reason</c>).</summary>
        Unstated = 0,

        /// <summary>It flies with the payload it was drawn for, or more.</summary>
        Flies = 1,

        /// <summary>It flies, but carries less than it was drawn for: the drawn payload falls short by <see cref="ProofVerdict.ShortByMs"/>.</summary>
        JustShort = 2,

        /// <summary>A stage after the first cannot hold itself up: <see cref="ProofVerdict.ThrustToWeight"/> at ignition, stage <see cref="ProofVerdict.Stage"/>.</summary>
        UpperStageTooWeak = 3,

        /// <summary>Its stages do not give the speed the orbit needs: the best climb was <see cref="ProofVerdict.ShortByMs"/> short (0: none came close).</summary>
        NotEnoughSpeed = 4,

        /// <summary>It does not leave the pad (<see cref="ProofVerdict.ThrustToWeight"/> at lift-off).</summary>
        DoesNotLiftOff = 5,

        /// <summary>Every climb broke it up.</summary>
        BreaksUp = 6,

        /// <summary>Its guidance found no way to the orbit.</summary>
        GuidanceFails = 7,

        /// <summary>The orbit cannot be flown from the site directly.</summary>
        OrbitNotReachable = 8,

        /// <summary>The parts cannot build the sheet (<see cref="ProofVerdict.Detail"/>: which part, in the flight side's plain words).</summary>
        CannotBeBuilt = 9,
    }

    /// <summary>
    /// A proof's verdict as data (immutable, SI): its kind and the numbers that kind speaks of. The payloads are the report's own
    /// (<see cref="ProofReport.PayloadKg"/>, <see cref="ProofReport.DesignPayloadKg"/>).
    /// </summary>
    public sealed class ProofVerdict
    {
        public static readonly ProofVerdict Unstated = new ProofVerdict(ProofVerdictKind.Unstated, 0, 0, 0, 0, string.Empty);
        public static readonly ProofVerdict Flies = new ProofVerdict(ProofVerdictKind.Flies, 0, 0, 0, 0, string.Empty);

        public ProofVerdict(ProofVerdictKind kind, double shortByMs, double thrustToWeight, int stage, int stageCount, string detail)
        {
            Kind = kind;
            ShortByMs = shortByMs;
            ThrustToWeight = thrustToWeight;
            Stage = stage;
            StageCount = stageCount;
            Detail = detail ?? string.Empty;
        }

        public ProofVerdictKind Kind { get; }

        /// <summary>Speed missing, m/s: at the drawn payload (just short) or on the best climb (not enough speed); 0 when not known.</summary>
        public double ShortByMs { get; }

        /// <summary>The thrust-to-weight the kind speaks of (the weak stage's at ignition, or lift-off's); 0 otherwise.</summary>
        public double ThrustToWeight { get; }

        /// <summary>The weak stage, 1 = the booster; 0 when the kind names none.</summary>
        public int Stage { get; }

        public int StageCount { get; }

        /// <summary>The flight side's own plain words where a kind needs them (the part that cannot be built); empty otherwise.</summary>
        public string Detail { get; }
    }

    /// <summary>
    /// A finished proof as the company takes it in (immutable; what an <c>AcceptProof</c> command carries): which record it answers
    /// (<see cref="Fingerprint"/>, <see cref="DestinationId"/>), whether the design flies there, the payload proven, the reserve at the
    /// payload the vehicle was drawn for, the trimmed program, and the verdict as a kind with its numbers (the screens word it).
    /// Made by the flight side (the simulation's Prove through the Gameplay adapter, or the stand-in); the company only stores it.
    /// </summary>
    public sealed class ProofReport
    {
        public ProofReport(string fingerprint, string destinationId, bool flies, double payloadKg, double designPayloadKg, double reserveMs, double reserveFraction,
            double upperStageDeltaVMs, ProofProgramSettings program, ProofVerdict verdict, int flights)
        {
            Fingerprint = fingerprint ?? string.Empty;
            DestinationId = destinationId ?? string.Empty;
            Flies = flies;
            PayloadKg = payloadKg;
            DesignPayloadKg = designPayloadKg;
            ReserveMs = reserveMs;
            ReserveFraction = reserveFraction;
            UpperStageDeltaVMs = upperStageDeltaVMs;
            Program = program ?? ProofProgramSettings.None;
            Verdict = verdict ?? ProofVerdict.Unstated;
            Flights = flights;
        }

        public string Fingerprint { get; }
        public string DestinationId { get; }

        /// <summary>True when a flight reached the destination (at <see cref="PayloadKg"/>).</summary>
        public bool Flies { get; }

        /// <summary>The heaviest payload a flight took there, kg (0 when nothing flies).</summary>
        public double PayloadKg { get; }

        /// <summary>The payload the proof's vehicle was drawn for, kg.</summary>
        public double DesignPayloadKg { get; }

        /// <summary>Δv left at orbit with the design payload, m/s; negative: short by that much.</summary>
        public double ReserveMs { get; }

        /// <summary>The same as a share of the upper stage's whole Δv.</summary>
        public double ReserveFraction { get; }

        /// <summary>The upper stage's whole Δv at the design payload, m/s (0 when not known).</summary>
        public double UpperStageDeltaVMs { get; }

        public ProofProgramSettings Program { get; }

        /// <summary>What the proof found: flies, just short (it flies, carrying less), or why it does not fly.</summary>
        public ProofVerdict Verdict { get; }

        public int Flights { get; }
    }

    /// <summary>
    /// A flight side that proves at once, on the calling thread — the stand-in's shape (<c>EstimateProofSource</c>). The simulation's
    /// proof takes seconds and runs off the main thread behind the Gameplay proof service; both end in the same <see cref="ProofReport"/>.
    /// </summary>
    public interface IProofSource
    {
        ProofReport Prove(FlightSheet sheet, string destinationId, string fingerprint);
    }
}
