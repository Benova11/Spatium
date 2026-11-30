using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    /// <summary>Per-destination performance of a sheet against a previous one and the rival (UX spec §14.8).</summary>
    public interface IPerformanceReader
    {
        IReadOnlyList<PerformanceRow> Performance(CompanyState state, DesignSheet sheet, DesignSheet previous, IReadOnlyList<string> proven);
    }

    public sealed class PerformanceReader : IPerformanceReader
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;
        readonly IFlightCostModel _cost;
        readonly ICompanyCalendar _calendar;

        public PerformanceReader(ScenarioDefinition scenario, IDesignPerformance performance, ISheetMapper mapper, IFlightCostModel cost, ICompanyCalendar calendar)
        {
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
        }

        public IReadOnlyList<PerformanceRow> Performance(CompanyState s, DesignSheet sheet, DesignSheet previous, IReadOnlyList<string> proven)
        {
            var rows = new List<PerformanceRow>();
            var flight = _mapper.ToFlight(sheet);
            var before = _mapper.ToFlight(previous);
            var rivalPrice = s.Rival.PriceCutMonth >= 0 ? _scenario.Rival.PriceMPerKg * (1 - _scenario.Tunables.Jobs.UndercutFraction) : _scenario.Rival.PriceMPerKg;
            foreach (var d in _scenario.Destinations)
            {
                if (d.OpenFromMonth > _calendar.LastMonth)
                    continue;
                var rivalFlies = false;
                foreach (var r in _scenario.Rival.Reach)
                    rivalFlies |= r.DestinationId == d.Id;
                var standing = _performance.Standing(s, flight, d.Id);
                var built = _performance.Standing(s, before, d.Id);
                rows.Add(new PerformanceRow
                {
                    Verdict = standing.Verdict, ProofFlights = standing.Flights, PreviousBasis = built.Basis,
                    SpeedToSpareAtPreviousMs = _performance.Estimate(s, flight, d.Id, built.PayloadKg).SpeedToSpareMs,
                    DestinationId = d.Id, DestinationName = d.Name, PayloadKg = standing.PayloadKg, CostPerKg = _cost.CostPerKg(s, sheet, d.Id),
                    PreviousPayloadKg = built.PayloadKg, PreviousCostPerKg = _cost.CostPerKg(s, previous, d.Id),
                    RivalCostPerKg = rivalFlies ? rivalPrice * 1000.0 : (double?)null, Proven = proven != null && Contains(proven, d.Id),
                    Basis = standing.Basis, EstimatePayloadKg = standing.EstimatePayloadKg, ReserveMs = standing.ReserveMs,
                    ReserveFraction = standing.ReserveFraction, DesignPayloadKg = standing.DesignPayloadKg,
                });
            }
            return rows;
        }

        static bool Contains(IReadOnlyList<string> list, string id)
        {
            for (var i = 0; i < list.Count; i++)
                if (list[i] == id)
                    return true;
            return false;
        }
    }

    /// <summary>The design desk: the designs, live read-outs for a draft, and the chief engineer's proposals (UX spec §14.7, 8, 10).</summary>
    public interface IDesignDeskReader
    {
        IReadOnlyList<DesignView> Designs();

        /// <summary>What a draft sheet would be as the next block of a design; <paramref name="target"/> may be null.</summary>
        DraftReadout Draft(string designId, DesignSheet draft, ProposalTarget target);

        IReadOnlyList<DesignProposal> Proposals(string designId, ProposalTarget target);

        /// <summary>
        /// <see cref="Draft(string,DesignSheet,ProposalTarget)"/> on a state the caller holds — a copy, for the desk's worker: the estimate's
        /// payload searches cost tens of milliseconds a sheet, too much for the frame in which a stepper is pressed. Touches nothing shared.
        /// </summary>
        DraftReadout Draft(CompanyState state, string designId, DesignSheet draft, ProposalTarget target);

        /// <summary><see cref="Proposals(string,ProposalTarget)"/> on a state the caller holds (the search is hundreds of sheets).</summary>
        IReadOnlyList<DesignProposal> Proposals(CompanyState state, string designId, ProposalTarget target);

        /// <summary>What the sheet's rows may be set to. Fixed for a year.</summary>
        SheetOptions Options();
    }

    public sealed class DesignDeskReader : IDesignDeskReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly IDesignFacts _facts;
        readonly IPerformanceReader _performance;
        readonly IChiefEngineer _chief;
        readonly IFitRules _fit;

        public DesignDeskReader(ScenarioDefinition scenario, ICompanyStateSource source, IDesignFacts facts, IPerformanceReader performance, IChiefEngineer chief,
            IFitRules fit)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _chief = chief ?? throw new ArgumentNullException(nameof(chief));
            _fit = fit ?? throw new ArgumentNullException(nameof(fit));
        }

        public IReadOnlyList<DesignView> Designs()
        {
            var s = _source.Current;
            var list = new List<DesignView>();
            foreach (var d in s.Designs)
            {
                var history = new List<DesignBlockView>();
                foreach (var h in d.History)
                    history.Add(new DesignBlockView { Block = h.Block, Flights = h.Flights, Failures = h.Failures, BuiltMonth = h.BuiltMonth, ReplacedMonth = h.ReplacedMonth });
                list.Add(new DesignView
                {
                    Id = d.Id, Name = d.Name, Block = d.Block, VariantOf = d.VariantOf, Booster = _facts.Stages.Stage(d.Sheet, 0), Upper = _facts.Stages.Stage(d.Sheet, 1),
                    FairingId = d.Sheet.FairingId, CostToBuild = _facts.Cost.Cost(s, d.Sheet), Proven = new List<string>(d.Proven), Flights = d.Flights,
                    Failures = d.Failures, ReadyMonth = d.ReadyMonth, BuiltMonth = d.BuiltMonth, History = history, OneEngineOnEverything = d.Sheet.Booster.EngineId == d.Sheet.Upper.EngineId,
                });
            }
            return list;
        }

        public DraftReadout Draft(string designId, DesignSheet draft, ProposalTarget target) => Draft(_source.Current, designId, draft, target);

        public DraftReadout Draft(CompanyState s, string designId, DesignSheet draft, ProposalTarget target)
        {
            var d = s.Design(designId);
            var problems = _facts.Office.CheckSheet(draft);
            var refusals = new List<string>(problems);
            var qualify = problems.Count == 0 ? _facts.Engines.NeedingQualification(s, draft) : Array.Empty<string>();
            foreach (var id in qualify)
            {
                var e = _scenario.Engine(id);
                refusals.Add("Qualify " + e.Name + " first — " + e.QualificationCostM.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                             " M, ready in " + e.QualificationMonths + " months.");
            }
            var change = problems.Count == 0 ? _facts.Office.ChangeCost(d.Sheet, draft) : DesignChangeCost.Nothing;
            if (problems.Count == 0 && change.CostM == 0)
                refusals.Add("Nothing changed.");
            if (problems.Count > 0)
                return new DraftReadout
                {
                    SheetProblems = problems, NeedsQualification = qualify, BuildRefusals = refusals, Change = change, FirstTimeItems = Array.Empty<FlightRisk>(),
                    RoutineParts = Array.Empty<FlightRisk>(), Performance = Array.Empty<PerformanceRow>(), JobFits = Array.Empty<DraftJobFit>(),
                    PreviousCostToBuild = _facts.Cost.Cost(s, d.Sheet),
                };
            var flight = _facts.Mapper.ToFlight(draft);
            var est = _facts.Performance.Estimate(s, flight, _scenario.Destinations[0].Id, 0);
            var probe = new DesignState { Sheet = draft };
            return new DraftReadout
            {
                SheetProblems = problems, NeedsQualification = qualify, BuildRefusals = refusals, Change = change, CostToBuild = _facts.Cost.Cost(s, draft),
                FirstTimeItems = _facts.Reliability.FirstTimeItems(s.Heritage, draft), RoutineParts = _facts.Reliability.RoutineParts(draft),
                LiftoffThrustToWeight = target != null ? _facts.Performance.Estimate(s, flight, target.DestinationId, target.PayloadKg).LiftoffThrustToWeight : est.LiftoffThrustToWeight,
                LiftoffFloor = est.LiftoffFloor, Performance = _performance.Performance(s, draft, d.Sheet, draft.SameAs(d.Sheet) ? d.Proven : null),
                TargetFit = target != null ? _fit.Fit(s, probe, target.DestinationId, target.PayloadKg, target.FairingId) : null,
                OneEngineOnEverything = draft.Booster.EngineId == draft.Upper.EngineId,
                UpperThrustToWeight = (target != null ? _facts.Performance.Estimate(s, flight, target.DestinationId, target.PayloadKg) : est).UpperThrustToWeight,
                PreviousCostToBuild = _facts.Cost.Cost(s, d.Sheet), JobFits = JobFits(s, d, probe),
            };
        }

        /// <summary>Every job open or signed, on the draft and on the block as built.</summary>
        IReadOnlyList<DraftJobFit> JobFits(CompanyState s, DesignState built, DesignState probe)
        {
            var list = new List<DraftJobFit>();
            foreach (var j in s.Jobs)
            {
                if (j.Status != JobStatus.Open && j.Status != JobStatus.Signed)
                    continue;
                var def = _scenario.Job(j.JobId);
                list.Add(new DraftJobFit
                {
                    JobId = def.Id, Title = def.Name, DestinationId = def.DestinationId, PayloadKg = def.PayloadKg, FairingId = def.FairingId, Status = j.Status,
                    Fit = _fit.Fit(s, probe, def.DestinationId, def.PayloadKg, def.FairingId),
                    CurrentFit = _fit.Fit(s, built, def.DestinationId, def.PayloadKg, def.FairingId),
                });
            }
            return list;
        }

        public IReadOnlyList<DesignProposal> Proposals(string designId, ProposalTarget target) => _chief.Propose(_source.Current, designId, target);

        public IReadOnlyList<DesignProposal> Proposals(CompanyState state, string designId, ProposalTarget target) => _chief.Propose(state, designId, target);

        public SheetOptions Options()
        {
            var t = _scenario.Tunables.Design;
            var booster = new List<string>();
            var upper = new List<string>();
            foreach (var e in _scenario.Engines)
            {
                if (!e.UpperStageOnly)
                    booster.Add(e.Id);
                upper.Add(e.Id);
            }
            var fairings = new List<string>();
            foreach (var f in _scenario.Fairings)
                fairings.Add(f.Id);
            return new SheetOptions
            {
                Booster = new StageOptions
                {
                    EngineIds = booster, MaxEngines = t.BoosterMaxEngines, TankLengthsM = _facts.Stages.TankLengths(0, t.BoosterMaxTankSteps, out var wide),
                    DiameterM = wide,
                },
                Upper = new StageOptions
                {
                    EngineIds = upper, MaxEngines = t.UpperMaxEngines, TankLengthsM = _facts.Stages.TankLengths(1, t.UpperMaxTankSteps, out var narrow),
                    DiameterM = narrow,
                },
                FairingIds = fairings,
            };
        }
    }

    /// <summary>A stage as the sheet shows it: engine, count, tank steps in metres and tonnes, recovery locked.</summary>
    public interface IStageReader
    {
        StageView Stage(DesignSheet sheet, int stage);

        /// <summary>The length of each tank step of a stage (0 = the booster), m: index 0 is step 1; and the stage's diameter, m (0: not known).</summary>
        IReadOnlyList<double> TankLengths(int stage, int maxSteps, out double diameterM);
    }

    public sealed class StageReader : IStageReader
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignCostInputs _inputs;
        readonly ISheetMapper _mapper;

        public StageReader(ScenarioDefinition scenario, IDesignCostInputs inputs, ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public StageView Stage(DesignSheet sheet, int stage)
        {
            var st = stage == 0 ? sheet.Booster : sheet.Upper;
            var tanks = _inputs.Bill(_mapper.ToFlight(sheet)).Stages[stage];
            return new StageView
            {
                EngineId = st.EngineId, EngineName = _scenario.Engine(st.EngineId).Name, EngineCount = st.EngineCount, TankSteps = st.TankSteps,
                TankLengthM = tanks.LengthM, PropellantKg = tanks.PropellantKg, RecoveryLocked = true,
            };
        }

        public IReadOnlyList<double> TankLengths(int stage, int maxSteps, out double diameterM)
        {
            var lengths = new double[Math.Max(0, maxSteps)];
            diameterM = 0;
            for (var step = 1; step <= maxSteps; step++)
            {
                // The starting rocket with this one tank changed: the bill's length is the step's, whatever the rest of the sheet.
                var sheet = _scenario.StartingDesign.Sheet.Copy();
                (stage == 0 ? sheet.Booster : sheet.Upper).TankSteps = step;
                var tanks = _inputs.Bill(_mapper.ToFlight(sheet)).Stages[stage];
                lengths[step - 1] = tanks.LengthM;
                diameterM = tanks.DiameterM;
            }
            return lengths;
        }
    }

    /// <summary>The design rules the desk reads from, grouped (the desk's facade).</summary>
    public interface IDesignFacts
    {
        IDesignOfficeQuery Office { get; }
        IEngineLinesQuery Engines { get; }
        IReliability Reliability { get; }
        IFlightCostModel Cost { get; }
        IDesignPerformance Performance { get; }
        ISheetMapper Mapper { get; }
        IStageReader Stages { get; }
    }

    public sealed class DesignFacts : IDesignFacts
    {
        public DesignFacts(IDesignOfficeQuery office, IEngineLinesQuery engines, IReliability reliability, IFlightCostModel cost, IDesignPerformance performance, ISheetMapper mapper,
            IStageReader stages)
        {
            Office = office ?? throw new ArgumentNullException(nameof(office));
            Engines = engines ?? throw new ArgumentNullException(nameof(engines));
            Reliability = reliability ?? throw new ArgumentNullException(nameof(reliability));
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            Performance = performance ?? throw new ArgumentNullException(nameof(performance));
            Mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            Stages = stages ?? throw new ArgumentNullException(nameof(stages));
        }

        public IDesignOfficeQuery Office { get; }
        public IEngineLinesQuery Engines { get; }
        public IReliability Reliability { get; }
        public IFlightCostModel Cost { get; }
        public IDesignPerformance Performance { get; }
        public ISheetMapper Mapper { get; }
        public IStageReader Stages { get; }
    }
}
