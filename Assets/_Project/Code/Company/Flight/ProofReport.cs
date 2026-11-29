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

    /// <summary>
    /// A finished proof as the company takes it in (immutable; what an <c>AcceptProof</c> command carries): which record it answers
    /// (<see cref="Fingerprint"/>, <see cref="DestinationId"/>), whether the design flies there, the payload proven, the reserve at the
    /// payload the vehicle was drawn for, the trimmed program, and the reason in plain words when it was refused or only just short.
    /// Made by the flight side (the simulation's Prove through the Gameplay adapter, or the stand-in); the company only stores it.
    /// </summary>
    public sealed class ProofReport
    {
        public ProofReport(string fingerprint, string destinationId, bool flies, double payloadKg, double designPayloadKg, double reserveMs, double reserveFraction,
            double upperStageDeltaVMs, ProofProgramSettings program, string reason, int flights)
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
            Reason = reason ?? string.Empty;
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

        /// <summary>Why it does not fly, or what a near miss carries; empty for a plain success.</summary>
        public string Reason { get; }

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
