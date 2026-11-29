using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    public enum ProposalTag
    {
        Cheap = 0,
        Capable = 1,
        Reliable = 2,
    }

    /// <summary>What the chief engineer is asked to design for: a payload to a destination, in a nose cover.</summary>
    public sealed class ProposalTarget
    {
        public ProposalTarget(string destinationId, double payloadKg, string fairingId)
        {
            DestinationId = destinationId;
            PayloadKg = payloadKg;
            FairingId = fairingId;
        }

        public string DestinationId { get; }
        public double PayloadKg { get; }
        public string FairingId { get; }
    }

    /// <summary>
    /// One proposal as structured data the screen phrases (UX spec §14 item 10): the sheet, its estimate for the target, the cost a
    /// flight, the change from the current block, what is new on it, its risk, the engines it needs qualified, and what it can carry
    /// to the next destination up. <see cref="Found"/> is false when nothing fits that brief.
    /// </summary>
    public sealed class DesignProposal
    {
        public DesignProposal(ProposalTag tag, bool found, DesignSheet sheet, FlightEstimate estimate, double flightCostM, DesignChangeCost change,
            IReadOnlyList<FlightRisk> firstTimeItems, double risk, IReadOnlyList<string> needsQualification, string nextDestinationId, double nextValue)
        {
            Tag = tag;
            Found = found;
            Sheet = sheet;
            Estimate = estimate;
            FlightCostM = flightCostM;
            Change = change;
            FirstTimeItems = firstTimeItems ?? Array.Empty<FlightRisk>();
            Risk = risk;
            NeedsQualification = needsQualification ?? Array.Empty<string>();
            NextDestinationId = nextDestinationId;
            NextValue = nextValue;
        }

        public ProposalTag Tag { get; }
        public bool Found { get; }
        public DesignSheet Sheet { get; }
        public FlightEstimate Estimate { get; }
        public double FlightCostM { get; }
        public DesignChangeCost Change { get; }
        public IReadOnlyList<FlightRisk> FirstTimeItems { get; }

        /// <summary>First-time risk plus routine risk (the paper's sum).</summary>
        public double Risk { get; }

        public IReadOnlyList<string> NeedsQualification { get; }
        public string NextDestinationId { get; }

        /// <summary>
        /// What "capable" is scored on: the payload it can take to <see cref="NextDestinationId"/>, kg (at the top of the ladder that is
        /// the target itself). Only under <see cref="CapableMeasure.PayloadOrSpeedToSpareAtTheTop"/> (the paper port) is it the speed to
        /// spare on the target in m/s at the top. NaN when not computed.
        /// </summary>
        public double NextValue { get; }
    }

    /// <summary>The chief engineer's three proposals for a target (paper <c>proposals</c>).</summary>
    public interface IChiefEngineer
    {
        IReadOnlyList<DesignProposal> Propose(CompanyState state, string designId, ProposalTarget target);
    }

    /// <summary>
    /// Searches every sheet in the limits (booster engines that are not upper-stage-only × all upper engines × tank steps × counts),
    /// keeps those that clear the lift-off floor with a minimum margin, then picks: <b>cheap</b> — lowest flight cost plus a third of the
    /// change, with margin ≥ 60 m/s; <b>reliable</b> — lowest weighted risk, margin ≥ 150; <b>capable</b> — most payload to the next
    /// destination up within a cost ceiling. Qualified engines first; unqualified ones only when nothing qualified does it.
    /// </summary>
    public sealed class ChiefEngineer : IChiefEngineer
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;
        readonly IFlightCostModel _cost;
        readonly IDesignOfficeQuery _office;
        readonly IReliability _reliability;
        readonly IEngineLinesQuery _engines;

        public ChiefEngineer(ScenarioDefinition scenario, IDesignPerformance performance, ISheetMapper mapper, IFlightCostModel cost, IDesignOfficeQuery office,
            IReliability reliability, IEngineLinesQuery engines)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _office = office ?? throw new ArgumentNullException(nameof(office));
            _reliability = reliability ?? throw new ArgumentNullException(nameof(reliability));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
        }

        sealed class Candidate
        {
            public DesignSheet Sheet;
            public FlightEstimate Estimate;
            public double FlightCost;
            public DesignChangeCost Change;
            public IReadOnlyList<FlightRisk> Items;
            public double Risk;
            public IReadOnlyList<string> Qualify;
            public double QualifyCost;
            public double ScoreCheap;
            public double ScoreReliable;
            public double NextValue = double.NaN;
        }

        public IReadOnlyList<DesignProposal> Propose(CompanyState state, string designId, ProposalTarget target)
        {
            var current = state.Design(designId).Sheet;
            var ce = _scenario.Tunables.ChiefEngineer;
            var dt = _scenario.Tunables.Design;
            var next = _scenario.Destination(target.DestinationId).NextFrontierId;
            var fairing = Rank(target.FairingId) > Rank(current.FairingId) ? target.FairingId : current.FairingId;

            var candidates = new List<Candidate>();
            foreach (var e1 in _scenario.Engines)
            {
                if (e1.UpperStageOnly)
                    continue;
                foreach (var e2 in _scenario.Engines)
                    for (var s1 = ce.BoosterMinTankSteps; s1 <= dt.BoosterMaxTankSteps; s1++)
                    for (var n1 = 1; n1 <= dt.BoosterMaxEngines; n1++)
                    for (var s2 = 1; s2 <= dt.UpperMaxTankSteps; s2++)
                    for (var n2 = 1; n2 <= dt.UpperMaxEngines; n2++)
                    {
                        var sheet = new DesignSheet(new StageDesign(e1.Id, n1, s1), new StageDesign(e2.Id, n2, s2), fairing);
                        var est = _performance.Estimate(state, _mapper.ToFlight(sheet), target.DestinationId, target.PayloadKg);
                        // The paper keeps candidates from 40 m/s, but no pick takes one under the cheap floor: skip scoring them.
                        if (!est.ClearsLiftoffFloor || est.SpeedToSpareMs < Math.Max(ce.CandidateMinMarginMs, Math.Min(ce.CheapMinMarginMs, ce.ReliableMinMarginMs)))
                            continue;
                        candidates.Add(Score(state, current, sheet, est, ce));
                    }
            }

            Candidate cheap = null, reliable = null, capable = null;
            foreach (var c in candidates)
            {
                if (c.Qualify.Count > 0)
                    continue;
                if (c.Estimate.SpeedToSpareMs >= ce.CheapMinMarginMs && (cheap == null || c.ScoreCheap < cheap.ScoreCheap))
                    cheap = c;
                if (c.Estimate.SpeedToSpareMs >= ce.ReliableMinMarginMs && (reliable == null || c.ScoreReliable < reliable.ScoreReliable))
                    reliable = c;
            }
            // Nothing flyable with qualified engines: the cheapest and safest ways with a new engine.
            foreach (var c in candidates)
            {
                if (c.Qualify.Count == 0)
                    continue;
                if ((cheap == null || cheap.Qualify.Count > 0) && c.Estimate.SpeedToSpareMs >= ce.CheapMinMarginMs &&
                    (cheap == null || c.ScoreCheap + c.QualifyCost / ce.CheapChangeDivisor < cheap.ScoreCheap + cheap.QualifyCost / ce.CheapChangeDivisor))
                    cheap = c;
                if ((reliable == null || reliable.Qualify.Count > 0) && c.Estimate.SpeedToSpareMs >= ce.ReliableMinMarginMs &&
                    (reliable == null || c.ScoreReliable < reliable.ScoreReliable))
                    reliable = c;
            }
            var cheapCost = cheap != null ? cheap.FlightCost : double.PositiveInfinity;
            foreach (var c in candidates)
            {
                if (c.Estimate.SpeedToSpareMs < ce.ReliableMinMarginMs)
                    continue;
                if (cheap != null && c.FlightCost > Math.Max(cheapCost * ce.CapableCostFactor, cheapCost + ce.CapableCostAddM))
                    continue;
                c.NextValue = next != target.DestinationId || ce.CapableMeasure == CapableMeasure.Payload
                    ? _performance.MaxPayloadKg(state, _mapper.ToFlight(c.Sheet), next)
                    : c.Estimate.SpeedToSpareMs;
                if (capable == null || c.NextValue > capable.NextValue + 1e-6 || (Math.Abs(c.NextValue - capable.NextValue) < 1e-6 && c.FlightCost < capable.FlightCost))
                    capable = c;
            }
            return new[] { Proposal(ProposalTag.Cheap, cheap, next), Proposal(ProposalTag.Capable, capable, next), Proposal(ProposalTag.Reliable, reliable, next) };
        }

        Candidate Score(CompanyState state, DesignSheet current, DesignSheet sheet, FlightEstimate est, ChiefEngineerTunables ce)
        {
            var qualify = _engines.NeedingQualification(state, sheet);
            double qualifyCost = 0;
            foreach (var id in qualify)
                qualifyCost += _scenario.Engine(id).QualificationCostM;
            var fc = _cost.Cost(state, sheet).TotalM;
            var change = _office.ChangeCost(current, sheet);
            var items = _reliability.FirstTimeItems(state.Heritage, sheet);
            var risk = _reliability.CombinedChance(items) + _reliability.CombinedChance(_reliability.RoutineParts(sheet));
            return new Candidate
            {
                Sheet = sheet, Estimate = est, FlightCost = fc, Change = change, Items = items, Risk = risk, Qualify = qualify, QualifyCost = qualifyCost,
                ScoreCheap = fc + change.CostM / ce.CheapChangeDivisor,
                ScoreReliable = risk * ce.ReliableRiskWeight + change.CostM * ce.ReliableChangeWeight + fc * ce.ReliableFlightCostWeight -
                                Math.Min(est.SpeedToSpareMs, ce.ReliableMarginCapMs) / ce.ReliableMarginDivisor,
            };
        }

        static DesignProposal Proposal(ProposalTag tag, Candidate c, string next) => c == null
            ? new DesignProposal(tag, false, null, null, 0, DesignChangeCost.Nothing, null, 0, null, next, double.NaN)
            : new DesignProposal(tag, true, c.Sheet, c.Estimate, c.FlightCost, c.Change, c.Items, c.Risk, c.Qualify, next, c.NextValue);

        int Rank(string fairingId)
        {
            for (var i = 0; i < _scenario.Fairings.Count; i++)
                if (_scenario.Fairings[i].Id == fairingId)
                    return i;
            return -1;
        }
    }
}
