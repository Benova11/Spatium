using System;
using Spatium.Company.Flight;

namespace Spatium.Company.State
{
    /// <summary>Where a proof record stands.</summary>
    public enum ProofStatus
    {
        /// <summary>A proof has been asked for and is not in yet: the record holds the instant estimate.</summary>
        Provisional = 0,

        /// <summary>The flight side does not prove this destination: the instant estimate is all there will be.</summary>
        EstimateOnly = 1,

        /// <summary>Flown in the simulation: the payload and the reserve are the proof's.</summary>
        Proven = 2,

        /// <summary>The proof found no way to fly the design there (<see cref="DesignProof.Verdict"/> says why).</summary>
        Refused = 3,
    }

    /// <summary>
    /// The ascent program a proof trimmed, as the settings needed to fly it again (SI): the open-loop settings the trim chose, the target
    /// it was flown to and the payload it was trimmed at. The flight side rebuilds its program from these over its own template.
    /// </summary>
    [Serializable]
    public sealed class ProofProgram
    {
        /// <summary>Air-relative speed at which the pitch-over starts, m/s.</summary>
        public double PitchOverSpeedMs;

        /// <summary>The pitch kick, rad.</summary>
        public double PitchKickRad;

        /// <summary>The max-Q bucket's limit, Pa.</summary>
        public double MaxDynamicPressurePa;

        /// <summary>The target circular orbit's altitude, m.</summary>
        public double TargetAltitudeM;

        /// <summary>The launch azimuth, rad from north towards east.</summary>
        public double LaunchAzimuthRad;

        /// <summary>The payload the program was trimmed at, kg (the design payload, or a lighter one when that was short).</summary>
        public double TrimPayloadKg;
    }

    /// <summary>
    /// What one sheet can do to one destination, as the company knows it (gate-4 S5): the instant estimate while a proof is awaited
    /// (<see cref="ProofStatus.Provisional"/>), then the proof's own figures. Keyed by <see cref="Fingerprint"/> — the sheet, the
    /// destination and the flight side's data identity — so a record made for another sheet or on other data never answers for this one.
    /// The company never makes a proof: an <c>AcceptProof</c> command carries the result in.
    /// </summary>
    [Serializable]
    public sealed class DesignProof
    {
        /// <summary>The inputs' fingerprint (<c>IProofFingerprint</c>): sheet, destination, flight-side data identity.</summary>
        public string Fingerprint = string.Empty;

        public string DestinationId = string.Empty;

        /// <summary>The sheet the record is for (what a proof flies).</summary>
        public DesignSheet Sheet = new DesignSheet();

        /// <summary>The design and block it was asked for (a draft on the desk: the design it is drawn from and its next block).</summary>
        public string DesignId = string.Empty;

        public int Block;
        public ProofStatus Status;

        /// <summary>The instant estimate's payload to the destination when the record was made, kg.</summary>
        public double EstimatePayloadKg;

        /// <summary>The payload to the destination, kg: the proof's once proven (0 when refused), the estimate's until then.</summary>
        public double PayloadKg;

        /// <summary>The payload the proof's vehicle was drawn for (its structure sized for it), kg; 0 until proven.</summary>
        public double DesignPayloadKg;

        /// <summary>The proof's reserve at the design payload: Δv left at orbit, m/s (negative: short by that much); 0 until proven.</summary>
        public double ReserveMs;

        /// <summary>The same reserve as a share of the upper stage's whole Δv; 0 until proven.</summary>
        public double ReserveFraction;

        /// <summary>The upper stage's whole Δv at the design payload, m/s (turns a speed into a reserve share); 0 until proven.</summary>
        public double UpperStageDeltaVMs;

        /// <summary>
        /// The proof's correction to the estimate's speed to spare, m/s: what the estimate says is left at the proven payload, less what it
        /// says is left at its own best payload. The proven curve is the estimate's less this. 0 until proven, and exactly 0 when the proof
        /// and the estimate agree on the payload.
        /// </summary>
        public double CalibrationMs;

        /// <summary>The trimmed program, to fly the proven flight again; default until proven.</summary>
        public ProofProgram Program = new ProofProgram();

        /// <summary>
        /// The flight side's own plain words where the verdict needs them (the part that cannot be built). In a save made before verdicts
        /// had kinds (S8 T5) it holds the whole verdict in words and <see cref="Verdict"/> is unstated: the screens show it as it is.
        /// </summary>
        public string Reason = string.Empty;

        /// <summary>What the proof found, as a kind (gate-4 S8; the screens word it); unstated until the proof is in.</summary>
        public ProofVerdictKind Verdict;

        /// <summary>The verdict's numbers: speed missing, m/s; the thrust-to-weight it speaks of; the weak stage (1 = the booster) of how many.</summary>
        public double VerdictShortByMs;

        public double VerdictThrustToWeight;
        public int VerdictStage;
        public int VerdictStageCount;

        /// <summary>Flights the proof flew (0 until it is in).</summary>
        public int Flights;

        public int RequestedMonth;

        /// <summary>The month the proof came in; -1 until then.</summary>
        public int AcceptedMonth = -1;
    }
}
