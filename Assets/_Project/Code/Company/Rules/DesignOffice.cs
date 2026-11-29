using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>What a change from one sheet to another costs: money, the refit time shown, and the fields changed.</summary>
    public sealed class DesignChangeCost
    {
        public static readonly DesignChangeCost Nothing = new DesignChangeCost(0, 0, 0, Array.Empty<string>());

        public DesignChangeCost(double costM, int refitWeeks, int refitMonths, IReadOnlyList<string> changedFields)
        {
            CostM = costM;
            RefitWeeks = refitWeeks;
            RefitMonths = refitMonths;
            ChangedFields = changedFields;
        }

        public double CostM { get; }
        public int RefitWeeks { get; }

        /// <summary>Whole months before the changed block can fly (0: at once, the paper game).</summary>
        public int RefitMonths { get; }

        /// <summary>Paper field keys: s1, s2, n1, n2, f, e1, e2.</summary>
        public IReadOnlyList<string> ChangedFields { get; }
    }

    /// <summary>The design office's answers: sheet limits and change costs. Changes nothing (what a read model is given).</summary>
    public interface IDesignOfficeQuery
    {
        /// <summary>Why a sheet cannot be built at all (out of range, an upper-stage engine on the booster); empty when it can.</summary>
        IReadOnlyList<string> CheckSheet(DesignSheet sheet);

        DesignChangeCost ChangeCost(DesignSheet from, DesignSheet to);
    }

    /// <summary>The design office: its answers (<see cref="IDesignOfficeQuery"/>), new blocks and variants.</summary>
    public interface IDesignOffice : IDesignOfficeQuery
    {
        /// <summary>Commit a new block of a design: pays the change, resets its proven routes (its next flights are first flights), asks for its proofs.</summary>
        RuleResult CommitBlock(CompanyState state, string designId, DesignSheet sheet);

        /// <summary>Tool a variant of the first rocket: pays the change from it plus tooling; ready next month.</summary>
        RuleResult AddVariant(CompanyState state, DesignSheet sheet, string name);
    }

    public sealed class DesignOffice : IDesignOffice
    {
        readonly ScenarioDefinition _scenario;
        readonly IEngineLinesQuery _engines;
        readonly ILedger _ledger;
        readonly ICompanyEvents _events;
        readonly IProofRequests _proofs;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;

        public DesignOffice(ScenarioDefinition scenario, IEngineLinesQuery engines, ILedger ledger, ICompanyEvents events, IProofRequests proofs,
            IDesignPerformance performance, ISheetMapper mapper)
        {
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public IReadOnlyList<string> CheckSheet(DesignSheet sheet)
        {
            var why = new List<string>();
            var d = _scenario.Tunables.Design;
            if (sheet == null || sheet.Booster == null || sheet.Upper == null)
            {
                why.Add("The sheet is incomplete.");
                return why;
            }
            if (!_scenario.HasEngine(sheet.Booster.EngineId) || !_scenario.HasEngine(sheet.Upper.EngineId))
                why.Add("There is no such engine.");
            else if (_scenario.Engine(sheet.Booster.EngineId).UpperStageOnly)
                why.Add(_scenario.Engine(sheet.Booster.EngineId).Name + " is for the upper stage only: its nozzle is made for vacuum.");
            if (!_scenario.HasFairing(sheet.FairingId))
                why.Add("There is no such nose cover.");
            if (sheet.Booster.TankSteps < 1 || sheet.Booster.TankSteps > d.BoosterMaxTankSteps || sheet.Upper.TankSteps < 1 || sheet.Upper.TankSteps > d.UpperMaxTankSteps ||
                sheet.Booster.EngineCount < 1 || sheet.Booster.EngineCount > d.BoosterMaxEngines || sheet.Upper.EngineCount < 1 || sheet.Upper.EngineCount > d.UpperMaxEngines)
                why.Add("Out of range.");
            if (why.Count == 0)
            {
                // The scenario's ranges are the company's; whether the parts take this many engines or this tank is the flight side's to say.
                var problem = _performance.BuildProblem(_mapper.ToFlight(sheet));
                if (problem.Length > 0)
                    why.Add("It cannot be built: " + problem + ".");
            }
            return why;
        }

        public DesignChangeCost ChangeCost(DesignSheet from, DesignSheet to)
        {
            if (from.SameAs(to))
                return DesignChangeCost.Nothing;
            var d = _scenario.Tunables.Design;
            var cost = d.BlockBaseM;
            var fields = new List<string>();
            void Field(bool changed, string key)
            {
                if (!changed)
                    return;
                cost += d.BlockPerFieldM;
                fields.Add(key);
            }
            Field(from.Booster.TankSteps != to.Booster.TankSteps, "s1");
            Field(from.Upper.TankSteps != to.Upper.TankSteps, "s2");
            Field(from.Booster.EngineCount != to.Booster.EngineCount, "n1");
            Field(from.Upper.EngineCount != to.Upper.EngineCount, "n2");
            Field(from.FairingId != to.FairingId, "f");
            var newEngine = false;
            if (from.Booster.EngineId != to.Booster.EngineId)
            {
                cost += d.EngineSwapM;
                fields.Add("e1");
                newEngine = true;
            }
            if (from.Upper.EngineId != to.Upper.EngineId)
            {
                cost += d.EngineSwapM;
                fields.Add("e2");
                newEngine = true;
            }
            var newCount = from.Booster.EngineCount != to.Booster.EngineCount || from.Upper.EngineCount != to.Upper.EngineCount;
            var weeks = newEngine ? d.RefitWeeksNewEngine : newCount ? d.RefitWeeksNewCount : d.RefitWeeks;
            var months = newEngine ? d.RefitMonthsNewEngine : newCount ? d.RefitMonthsNewCount : d.RefitMonths;
            return new DesignChangeCost(cost, weeks, months, fields);
        }

        public RuleResult CommitBlock(CompanyState state, string designId, DesignSheet sheet)
        {
            if (!state.HasDesign(designId))
                return RuleResult.Refused("No rocket.");
            var why = new List<string>(CheckSheet(sheet));
            if (why.Count == 0)
                AddQualificationReason(state, sheet, why);
            if (why.Count > 0)
                return RuleResult.Refused(why);
            var design = state.Design(designId);
            var change = ChangeCost(design.Sheet, sheet);
            if (change.CostM == 0)
                return RuleResult.Refused("Nothing changed.");
            _ledger.Post(state, LedgerCategory.DesignChange, -change.CostM, design.Name + " Block " + (design.Block + 1));
            design.History.Add(new DesignBlockRecord
            {
                Block = design.Block, Sheet = design.Sheet.Copy(), Flights = design.Flights, Failures = design.Failures, BuiltMonth = design.BuiltMonth,
                ReplacedMonth = state.Month,
            });
            design.Block += 1;
            design.Sheet = sheet.Copy();
            design.Proven.Clear();
            design.BuiltMonth = state.Month;
            design.ReadyMonth = state.Month + change.RefitMonths;
            _proofs.RequestFor(state, design);
            // Ready at once (the paper game): say so now. Otherwise the month it is ready opens with the event (Lookahead).
            if (change.RefitMonths == 0)
                _events.Raise(state, CompanyEventType.DesignReady, design.Name + " Block " + design.Block + " is ready. Its first flight to each orbit waits for your go.",
                    design.Id);
            else
                _events.Raise(state, CompanyEventType.DesignOrdered, design.Name + " Block " + design.Block + " is ordered: the refit takes " + change.RefitWeeks +
                                                                     " weeks.", design.Id);
            return RuleResult.Done;
        }

        public RuleResult AddVariant(CompanyState state, DesignSheet sheet, string name)
        {
            var why = new List<string>(CheckSheet(sheet));
            if (why.Count == 0)
                AddQualificationReason(state, sheet, why);
            if (state.Designs.Count >= _scenario.Tunables.Design.MaxDesigns)
                why.Add("Three variants is all the factory can tool for.");
            if (why.Count > 0)
                return RuleResult.Refused(why);
            var baseDesign = state.Designs[0];
            var change = ChangeCost(baseDesign.Sheet, sheet);
            var cost = change.CostM + _scenario.Tunables.Design.VariantToolingM;
            var id = "d" + state.NextDesignNumber++;
            var label = string.IsNullOrEmpty(name) ? baseDesign.Name + " " + id : name;
            _ledger.Post(state, LedgerCategory.DesignChange, -cost, label + " tooling");
            var variant = new DesignState
            {
                Id = id, Name = label, Block = 1, Sheet = sheet.Copy(), ReadyMonth = state.Month + Math.Max(1, change.RefitMonths), BuiltMonth = state.Month,
                VariantOf = baseDesign.Id,
            };
            state.Designs.Add(variant);
            _proofs.RequestFor(state, variant);
            return RuleResult.Done;
        }

        void AddQualificationReason(CompanyState state, DesignSheet sheet, List<string> why)
        {
            var need = _engines.NeedingQualification(state, sheet);
            if (need.Count == 0)
                return;
            var names = new List<string>();
            foreach (var id in need)
                names.Add(_scenario.Engine(id).Name);
            why.Add("Qualify " + string.Join(" and ", names) + " first.");
        }
    }
}
