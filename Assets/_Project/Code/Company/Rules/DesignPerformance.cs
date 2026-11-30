using System;
using System.Globalization;
using System.Text;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>
    /// The fingerprint of a proof's inputs: the sheet, the destination and the flight side's data identity
    /// (<see cref="IFlightEstimator.ModelId"/>). Two questions with the same fingerprint have the same answer; a record whose
    /// fingerprint is not the current one for its design is stale.
    /// </summary>
    public interface IProofFingerprint
    {
        string Of(FlightSheet sheet, string destinationId);
    }

    /// <summary>Readable, not hashed: "paper-1|polar|std|torch*5:7|torch*1:6" (model, destination, nose cover, then engine*count:tank steps per stage, booster first).</summary>
    public sealed class ProofFingerprint : IProofFingerprint
    {
        readonly IFlightEstimator _estimator;

        public ProofFingerprint(IFlightEstimator estimator)
        {
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
        }

        public string Of(FlightSheet sheet, string destinationId)
        {
            var text = new StringBuilder(64);
            text.Append(_estimator.ModelId).Append('|').Append(destinationId).Append('|').Append(sheet.FairingId);
            for (var i = 0; i < sheet.Stages.Count; i++)
            {
                var s = sheet.Stages[i];
                text.Append('|').Append(s.EngineId).Append('*').Append(s.EngineCount.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(s.TankSteps.ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }
    }

    /// <summary>What the company's numbers for a sheet and destination rest on.</summary>
    public enum PerformanceBasis
    {
        /// <summary>Nobody has asked for a proof of this sheet: the instant estimate.</summary>
        Unrequested = 0,

        /// <summary>A proof is asked for and not in yet: the instant estimate, provisional.</summary>
        Awaited = 1,

        /// <summary>The flight side does not prove this destination: the instant estimate, for good.</summary>
        EstimateOnly = 2,

        /// <summary>Flown in the simulation.</summary>
        Proven = 3,

        /// <summary>The proof found no way to fly it there.</summary>
        Refused = 4,

        /// <summary>The design's record was made for another sheet or on other flight-side data: the instant estimate until it is proven again.</summary>
        Stale = 5,
    }

    /// <summary>
    /// Where a sheet stands to a destination (immutable; what a screen shows beside the numbers): the basis, the payload now and the
    /// instant estimate's (the result card's "the hall estimated 1.40 t; the flight found 1.45 t"), the proof's reserve at the payload
    /// its vehicle was drawn for, its program, and the proof's verdict as a kind with its numbers (a refusal's cause, a near miss).
    /// </summary>
    public sealed class PerformanceStanding
    {
        public PerformanceStanding(PerformanceBasis basis, double payloadKg, double estimatePayloadKg, double designPayloadKg, double reserveMs,
            double reserveFraction, ProofProgramSettings program, ProofVerdict verdict, int flights)
        {
            Basis = basis;
            PayloadKg = payloadKg;
            EstimatePayloadKg = estimatePayloadKg;
            DesignPayloadKg = designPayloadKg;
            ReserveMs = reserveMs;
            ReserveFraction = reserveFraction;
            Program = program ?? ProofProgramSettings.None;
            Verdict = verdict ?? ProofVerdict.Unstated;
            Flights = flights;
        }

        public PerformanceBasis Basis { get; }

        /// <summary>True when the numbers are a proof's (flown, or refused by flying), false while they are the estimate's.</summary>
        public bool IsProof => Basis == PerformanceBasis.Proven || Basis == PerformanceBasis.Refused;

        /// <summary>True when a proof is still to come (asked for, or to be asked for again): money that needs a proven number waits.</summary>
        public bool AwaitsProof => Basis == PerformanceBasis.Awaited || Basis == PerformanceBasis.Stale || Basis == PerformanceBasis.Unrequested;

        public double PayloadKg { get; }
        public double EstimatePayloadKg { get; }
        public double DesignPayloadKg { get; }
        public double ReserveMs { get; }
        public double ReserveFraction { get; }
        public ProofProgramSettings Program { get; }

        /// <summary>The proof's verdict (its detail: the record's own words — see <c>DesignProof.Reason</c>); unstated without a proof.</summary>
        public ProofVerdict Verdict { get; }

        public int Flights { get; }
    }

    /// <summary>
    /// What a design can do — the question every rule and read model asks, answered from the proof records in the company state
    /// (gate-4 S5). It never flies anything and never waits: a proven record gives the proof's payload, and the estimate's curve moved by
    /// the proof's correction for any other payload; a record still awaited, or no record at all, gives the instant estimate
    /// (<see cref="IFlightEstimator"/>). With a proof that agrees with the estimate (the stand-in's), the answers are the estimate's, bit for bit.
    /// </summary>
    public interface IDesignPerformance
    {
        /// <summary>Why the flight side's parts cannot build the sheet, in plain words; empty when they can.</summary>
        string BuildProblem(FlightSheet sheet);

        /// <summary>Nominal performance carrying <paramref name="payloadKg"/> to the destination.</summary>
        FlightEstimate Estimate(CompanyState state, FlightSheet sheet, string destinationId, double payloadKg);

        /// <summary>The most it carries there, kg (0 = cannot reach).</summary>
        double MaxPayloadKg(CompanyState state, FlightSheet sheet, string destinationId);

        /// <summary>The most it carries there keeping <paramref name="speedToSpareMs"/> of nominal margin, kg.</summary>
        double PayloadWithMarginKg(CompanyState state, FlightSheet sheet, string destinationId, double speedToSpareMs);

        /// <summary>The chance the flight's own variation leaves it short with this payload (0–1).</summary>
        double ShortfallChance(CompanyState state, FlightSheet sheet, string destinationId, double payloadKg);

        /// <summary>Where a sheet stands to a destination (<see cref="PerformanceBasis.Unrequested"/> when it has no record).</summary>
        PerformanceStanding Standing(CompanyState state, FlightSheet sheet, string destinationId);

        /// <summary>
        /// Where a design's current block stands: as <see cref="Standing"/> for its sheet, and <see cref="PerformanceBasis.Stale"/> when the
        /// only record it has for this block was made for another sheet or on other flight-side data.
        /// </summary>
        PerformanceStanding StandingOf(CompanyState state, DesignState design, string destinationId);
    }

    public sealed class DesignPerformance : IDesignPerformance
    {
        readonly IFlightEstimator _estimator;
        readonly IProofFingerprint _fingerprint;
        readonly ISheetMapper _mapper;

        public DesignPerformance(IFlightEstimator estimator, IProofFingerprint fingerprint, ISheetMapper mapper)
        {
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
            _fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public string BuildProblem(FlightSheet sheet) => _estimator.BuildProblem(sheet);

        public FlightEstimate Estimate(CompanyState state, FlightSheet sheet, string destinationId, double payloadKg)
        {
            var e = _estimator.Estimate(sheet, destinationId, payloadKg);
            var p = state.Proof(_fingerprint.Of(sheet, destinationId), destinationId);
            if (p == null)
                return e;
            switch (p.Status)
            {
                case ProofStatus.Proven:
                    // The proof measured what the estimate guessed (the losses): the estimate's curve, moved so it meets the proven payload.
                    var sharePerMs = p.UpperStageDeltaVMs > 0 ? 1.0 / p.UpperStageDeltaVMs : 0.0;
                    return new FlightEstimate(e.SpeedToSpareMs - p.CalibrationMs, e.ReserveFraction - p.CalibrationMs * sharePerMs, e.LiftoffThrustToWeight,
                        e.LiftoffFloor, e.UpperThrustToWeight);
                case ProofStatus.Refused:
                    return new FlightEstimate(Math.Min(e.SpeedToSpareMs, p.ReserveMs), Math.Min(e.ReserveFraction, p.ReserveFraction), e.LiftoffThrustToWeight,
                        e.LiftoffFloor, e.UpperThrustToWeight);
                default:
                    return e;
            }
        }

        public double MaxPayloadKg(CompanyState state, FlightSheet sheet, string destinationId)
        {
            var p = state.Proof(_fingerprint.Of(sheet, destinationId), destinationId);
            return p != null ? p.PayloadKg : _estimator.MaxPayloadKg(sheet, destinationId);
        }

        public double PayloadWithMarginKg(CompanyState state, FlightSheet sheet, string destinationId, double speedToSpareMs)
        {
            var p = state.Proof(_fingerprint.Of(sheet, destinationId), destinationId);
            if (p == null)
                return _estimator.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs);
            switch (p.Status)
            {
                case ProofStatus.Proven:
                    return Math.Min(p.PayloadKg, _estimator.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs + p.CalibrationMs));
                case ProofStatus.Refused:
                    return 0;
                default:
                    return _estimator.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs);
            }
        }

        public double ShortfallChance(CompanyState state, FlightSheet sheet, string destinationId, double payloadKg)
        {
            var p = state.Proof(_fingerprint.Of(sheet, destinationId), destinationId);
            if (p == null)
                return _estimator.ShortfallChance(sheet, destinationId, payloadKg, 0);
            switch (p.Status)
            {
                case ProofStatus.Proven:
                    return _estimator.ShortfallChance(sheet, destinationId, payloadKg, p.CalibrationMs);
                case ProofStatus.Refused:
                    return 1;
                default:
                    return _estimator.ShortfallChance(sheet, destinationId, payloadKg, 0);
            }
        }

        public PerformanceStanding Standing(CompanyState state, FlightSheet sheet, string destinationId)
        {
            var p = state.Proof(_fingerprint.Of(sheet, destinationId), destinationId);
            if (p == null)
            {
                var kg = _estimator.MaxPayloadKg(sheet, destinationId);
                return new PerformanceStanding(PerformanceBasis.Unrequested, kg, kg, 0, 0, 0, ProofProgramSettings.None, ProofVerdict.Unstated, 0);
            }
            return new PerformanceStanding(BasisOf(p.Status), p.PayloadKg, p.EstimatePayloadKg, p.DesignPayloadKg, p.ReserveMs, p.ReserveFraction,
                new ProofProgramSettings(p.Program.PitchOverSpeedMs, p.Program.PitchKickRad, p.Program.MaxDynamicPressurePa, p.Program.TargetAltitudeM,
                    p.Program.LaunchAzimuthRad, p.Program.TrimPayloadKg),
                new ProofVerdict(p.Verdict, p.VerdictShortByMs, p.VerdictThrustToWeight, p.VerdictStage, p.VerdictStageCount, p.Reason), p.Flights);
        }

        public PerformanceStanding StandingOf(CompanyState state, DesignState design, string destinationId)
        {
            var standing = Standing(state, _mapper.ToFlight(design.Sheet), destinationId);
            if (standing.Basis != PerformanceBasis.Unrequested)
                return standing;
            foreach (var p in state.Proofs)
                if (p.DesignId == design.Id && p.Block == design.Block && p.DestinationId == destinationId)
                    return new PerformanceStanding(PerformanceBasis.Stale, standing.PayloadKg, standing.EstimatePayloadKg, 0, 0, 0, ProofProgramSettings.None,
                        ProofVerdict.Unstated, 0);
            return standing;
        }

        /// <summary>The one table from a record's status to what the numbers rest on.</summary>
        static PerformanceBasis BasisOf(ProofStatus status)
        {
            switch (status)
            {
                case ProofStatus.Proven:
                    return PerformanceBasis.Proven;
                case ProofStatus.Refused:
                    return PerformanceBasis.Refused;
                case ProofStatus.EstimateOnly:
                    return PerformanceBasis.EstimateOnly;
                default:
                    return PerformanceBasis.Awaited;
            }
        }
    }
}
