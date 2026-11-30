using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>A proof the flight side is asked to make: the record it answers and the sheet to fly.</summary>
    public sealed class ProofTicket
    {
        public ProofTicket(string fingerprint, string destinationId, string designId, int block, FlightSheet sheet)
        {
            Fingerprint = fingerprint;
            DestinationId = destinationId;
            DesignId = designId;
            Block = block;
            Sheet = sheet;
        }

        public string Fingerprint { get; }
        public string DestinationId { get; }
        public string DesignId { get; }
        public int Block { get; }
        public FlightSheet Sheet { get; }
    }

    /// <summary>What the proof service reads to know its work. Changes nothing.</summary>
    public interface IProofQueue
    {
        /// <summary>The records still awaiting a proof under the flight side's current data (a stale record is nobody's work), oldest first.</summary>
        IReadOnlyList<ProofTicket> Pending(CompanyState state);

        /// <summary>
        /// The designs whose current sheet has a destination with no record under today's fingerprint (a stale record after the flight
        /// side's data changed, or none): the proof service asks for those again with a <c>RenewProofs</c> command.
        /// </summary>
        IReadOnlyList<string> DesignsToRequest(CompanyState state);

        /// <summary>
        /// True when every destination already has a record under the sheet's fingerprint: asking again would write nothing
        /// (<see cref="IProofDesk.Request"/> refuses it), and what is still awaited of them is already the proof service's work.
        /// False for a design that is not there or a sheet that is incomplete.
        /// </summary>
        bool Asked(CompanyState state, string designId, DesignSheet sheet);
    }

    /// <summary>Asks for the proofs of a design's current block (what the design office and a new game do when a sheet is committed).</summary>
    public interface IProofRequests
    {
        void RequestFor(CompanyState state, DesignState design);
    }

    /// <summary>
    /// The proof records' rules: a request writes one provisional record per destination holding the instant estimate; an accepted proof
    /// fills it in. The company never flies anything — the result arrives in a command — so the same command log gives the same records.
    /// </summary>
    public interface IProofDesk : IProofRequests
    {
        /// <summary>Ask for the proofs of a sheet drawn from a design (a draft on the desk, before it is built). Refused when every record is already there.</summary>
        RuleResult Request(CompanyState state, string designId, DesignSheet sheet);

        /// <summary>
        /// Take back the request for a draft's proofs (the desk's Cancel): its records still awaited are dropped, so nobody flies them.
        /// Only a draft's — the next block of a design; a built block's proofs are the company's to have. Refused when none is awaited.
        /// </summary>
        RuleResult Withdraw(CompanyState state, string designId, DesignSheet sheet);

        /// <summary>Take a finished proof into its record. Refused when nobody asked for it or it is already in.</summary>
        RuleResult Accept(CompanyState state, ProofReport report);
    }

    public sealed class ProofDesk : IProofDesk, IProofQueue
    {
        readonly ScenarioDefinition _scenario;
        readonly IFlightEstimator _estimator;
        readonly IProofFingerprint _fingerprint;
        readonly ISheetMapper _mapper;

        /// <summary>Every record of the sheet is already there (<see cref="Asked"/> answers that without asking; nobody compares this text).</summary>
        const string AlreadyAskedFor = "That sheet's proofs are already asked for.";

        public ProofDesk(ScenarioDefinition scenario, IFlightEstimator estimator, IProofFingerprint fingerprint, ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
            _fingerprint = fingerprint ?? throw new ArgumentNullException(nameof(fingerprint));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public void RequestFor(CompanyState state, DesignState design) => Write(state, design.Id, design.Block, design.Sheet);

        public RuleResult Request(CompanyState state, string designId, DesignSheet sheet)
        {
            if (!state.HasDesign(designId))
                return RuleResult.Refused("No rocket.");
            if (!Complete(sheet))
                return RuleResult.Refused("The sheet is incomplete.");
            var design = state.Design(designId);
            // A draft is the design's next block; the block's own sheet asked again (stale records) is the block itself.
            var block = sheet.SameAs(design.Sheet) ? design.Block : design.Block + 1;
            return Write(state, designId, block, sheet) > 0 ? RuleResult.Done : RuleResult.Refused(AlreadyAskedFor);
        }

        bool Complete(DesignSheet sheet) => sheet != null && sheet.Booster != null && sheet.Upper != null && _scenario.HasEngine(sheet.Booster.EngineId) &&
                                            _scenario.HasEngine(sheet.Upper.EngineId) && _scenario.HasFairing(sheet.FairingId);

        public bool Asked(CompanyState state, string designId, DesignSheet sheet)
        {
            if (!state.HasDesign(designId) || !Complete(sheet))
                return false;
            var flight = _mapper.ToFlight(sheet);
            foreach (var dest in _scenario.Destinations)
                if (state.Proof(_fingerprint.Of(flight, dest.Id), dest.Id) == null)
                    return false;
            return true;
        }

        public RuleResult Withdraw(CompanyState state, string designId, DesignSheet sheet)
        {
            if (!state.HasDesign(designId) || sheet == null || sheet.Booster == null || sheet.Upper == null)
                return RuleResult.Refused("No rocket.");
            var block = state.Design(designId).Block + 1;
            var flight = _mapper.ToFlight(sheet);
            var dropped = 0;
            foreach (var dest in _scenario.Destinations)
            {
                var fingerprint = _fingerprint.Of(flight, dest.Id);
                dropped += state.Proofs.RemoveAll(x => x.Status == ProofStatus.Provisional && x.DesignId == designId && x.Block == block &&
                                                       x.DestinationId == dest.Id && x.Fingerprint == fingerprint);
            }
            return dropped > 0 ? RuleResult.Done : RuleResult.Refused("No proof of that sheet is awaited.");
        }

        public RuleResult Accept(CompanyState state, ProofReport report)
        {
            if (report == null)
                return RuleResult.Refused("No proof.");
            var p = state.Proof(report.Fingerprint, report.DestinationId);
            if (p == null)
                return RuleResult.Refused("Nobody asked for that proof.");
            if (p.Status != ProofStatus.Provisional)
                return RuleResult.Refused("That proof is already in.");
            var flies = report.Flies && report.PayloadKg > 0;
            p.Status = flies ? ProofStatus.Proven : ProofStatus.Refused;
            p.PayloadKg = flies ? report.PayloadKg : 0;
            p.DesignPayloadKg = report.DesignPayloadKg;
            p.ReserveMs = report.ReserveMs;
            p.ReserveFraction = report.ReserveFraction;
            p.UpperStageDeltaVMs = report.UpperStageDeltaVMs;
            p.CalibrationMs = flies ? Calibration(p) : 0;
            p.Program = new ProofProgram
            {
                PitchOverSpeedMs = report.Program.PitchOverSpeedMs, PitchKickRad = report.Program.PitchKickRad,
                MaxDynamicPressurePa = report.Program.MaxDynamicPressurePa, TargetAltitudeM = report.Program.TargetAltitudeM,
                LaunchAzimuthRad = report.Program.LaunchAzimuthRad, TrimPayloadKg = report.Program.TrimPayloadKg,
            };
            p.Reason = report.Verdict.Detail;
            p.Verdict = report.Verdict.Kind;
            p.VerdictShortByMs = report.Verdict.ShortByMs;
            p.VerdictThrustToWeight = report.Verdict.ThrustToWeight;
            p.VerdictStage = report.Verdict.Stage;
            p.VerdictStageCount = report.Verdict.StageCount;
            p.Flights = report.Flights;
            p.AcceptedMonth = state.Month;
            return RuleResult.Done;
        }

        public IReadOnlyList<ProofTicket> Pending(CompanyState state)
        {
            var list = new List<ProofTicket>();
            foreach (var p in state.Proofs)
            {
                if (p.Status != ProofStatus.Provisional)
                    continue;
                // A record made on other flight-side data (a save from another build's parts) is not flown: its answer would be filed
                // under a fingerprint nothing reads. DesignsToRequest has the design asked again under today's.
                var flight = _mapper.ToFlight(p.Sheet);
                if (_fingerprint.Of(flight, p.DestinationId) == p.Fingerprint)
                    list.Add(new ProofTicket(p.Fingerprint, p.DestinationId, p.DesignId, p.Block, flight));
            }
            return list;
        }

        public IReadOnlyList<string> DesignsToRequest(CompanyState state)
        {
            var list = new List<string>();
            foreach (var d in state.Designs)
            {
                var sheet = _mapper.ToFlight(d.Sheet);
                foreach (var dest in _scenario.Destinations)
                    if (state.Proof(_fingerprint.Of(sheet, dest.Id), dest.Id) == null)
                    {
                        list.Add(d.Id);
                        break;
                    }
            }
            return list;
        }

        /// <summary>
        /// One record per destination that has none under the sheet's fingerprint, holding the instant estimate. A record still awaited for
        /// the same design and block but another sheet is a superseded draft: dropped, so nobody flies it. Returns the records written.
        /// </summary>
        int Write(CompanyState state, string designId, int block, DesignSheet sheet)
        {
            var flight = _mapper.ToFlight(sheet);
            var written = 0;
            foreach (var dest in _scenario.Destinations)
            {
                var fingerprint = _fingerprint.Of(flight, dest.Id);
                state.Proofs.RemoveAll(x => x.Status == ProofStatus.Provisional && x.DesignId == designId && x.Block == block && x.DestinationId == dest.Id &&
                                            x.Fingerprint != fingerprint);
                if (state.Proof(fingerprint, dest.Id) != null)
                    continue;
                var kg = _estimator.MaxPayloadKg(flight, dest.Id);
                state.Proofs.Add(new DesignProof
                {
                    Fingerprint = fingerprint, DestinationId = dest.Id, Sheet = sheet.Copy(), DesignId = designId, Block = block,
                    Status = _estimator.Proves(dest.Id) ? ProofStatus.Provisional : ProofStatus.EstimateOnly, EstimatePayloadKg = kg, PayloadKg = kg,
                    RequestedMonth = state.Month,
                });
                written++;
            }
            return written;
        }

        /// <summary>
        /// What the estimate says is left at the proven payload, less what it says is left at its own best payload (its search's residue, or
        /// the margin its lift-off floor leaves): the proven curve is the estimate's less this, and meets zero where the proof found it.
        /// Exactly 0 when the two payloads are the same number.
        /// </summary>
        double Calibration(DesignProof p)
        {
            var flight = _mapper.ToFlight(p.Sheet);
            var atProven = _estimator.Estimate(flight, p.DestinationId, p.PayloadKg).SpeedToSpareMs;
            var atOwn = p.EstimatePayloadKg > 0 ? _estimator.Estimate(flight, p.DestinationId, p.EstimatePayloadKg).SpeedToSpareMs : 0;
            return atProven - atOwn;
        }
    }

    /// <summary>Opens a design's route to a destination after a successful first flight there — only on a number that can stand.</summary>
    public interface IRouteBook
    {
        /// <summary>
        /// The block's first success to the destination: the route opens when its numbers are proven (or the destination is one the flight
        /// side never proves). On a provisional estimate it does not; the next flight there is a first flight again.
        /// </summary>
        void Open(CompanyState state, DesignState design, string destinationId);
    }

    public sealed class RouteBook : IRouteBook
    {
        readonly IDesignPerformance _performance;

        public RouteBook(IDesignPerformance performance)
        {
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
        }

        public void Open(CompanyState state, DesignState design, string destinationId)
        {
            if (design.Proven.Contains(destinationId))
                return;
            var basis = _performance.StandingOf(state, design, destinationId).Basis;
            if (basis == PerformanceBasis.Proven || basis == PerformanceBasis.EstimateOnly)
                design.Proven.Add(destinationId);
        }
    }
}
