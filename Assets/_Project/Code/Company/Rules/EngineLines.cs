using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The engine lines' figures: unit cost on the learning curve, what needs qualifying, what is grounded. Changes nothing (what a read model is given).</summary>
    public interface IEngineLinesQuery
    {
        /// <summary>Cost of the n-th unit ever built (n ≥ 1): first unit × n^log2(learning rate).</summary>
        double UnitCostM(string engineId, int n);

        /// <summary>Cost of the next <paramref name="count"/> units after <paramref name="built"/>.</summary>
        double CostOfUnitsM(string engineId, int built, int count);

        /// <summary>The sheet's engines that still need qualifying, booster's first, each once.</summary>
        IReadOnlyList<string> NeedingQualification(CompanyState state, DesignSheet sheet);

        bool IsGrounded(CompanyState state, string engineId, int month);
    }

    /// <summary>Engine lines: their figures (<see cref="IEngineLinesQuery"/>) and qualification as it is paid for and completed.</summary>
    public interface IEngineLines : IEngineLinesQuery
    {
        /// <summary>Start qualifying an engine: paid month by month over its qualification months.</summary>
        RuleResult Qualify(CompanyState state, string engineId);

        /// <summary>Month end: pay this month's share of each qualification under way and complete those due.</summary>
        void AdvanceQualification(CompanyState state, int month);
    }

    public sealed class EngineLines : IEngineLines
    {
        readonly ScenarioDefinition _scenario;
        readonly ILedger _ledger;
        readonly INewsWire _news;
        readonly ICompanyEvents _events;
        readonly ICompanyCalendar _calendar;
        readonly double _learningExponent;

        public EngineLines(ScenarioDefinition scenario, ILedger ledger, INewsWire news, ICompanyEvents events, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _learningExponent = Math.Log(scenario.Tunables.Economy.LearningRate) / Math.Log(2);
        }

        public double UnitCostM(string engineId, int n) => _scenario.Engine(engineId).FirstUnitCostM * Math.Pow(n, _learningExponent);

        public double CostOfUnitsM(string engineId, int built, int count)
        {
            double c = 0;
            for (var k = 1; k <= count; k++)
                c += UnitCostM(engineId, built + k);
            return c;
        }

        public IReadOnlyList<string> NeedingQualification(CompanyState state, DesignSheet sheet)
        {
            var list = new List<string>(2);
            foreach (var id in new[] { sheet.Booster.EngineId, sheet.Upper.EngineId })
                if (!list.Contains(id) && !state.EngineLine(id).Qualified)
                    list.Add(id);
            return list;
        }

        public bool IsGrounded(CompanyState state, string engineId, int month) => state.EngineLine(engineId).GroundedThroughMonth >= month;

        public RuleResult Qualify(CompanyState state, string engineId)
        {
            if (!_scenario.HasEngine(engineId))
                return RuleResult.Refused("There is no such engine.");
            var line = state.EngineLine(engineId);
            if (line.Qualified || line.QualificationReadyMonth >= 0)
                return RuleResult.Refused(_scenario.Engine(engineId).Name + " is already qualified or under way.");
            line.QualificationReadyMonth = state.Month + _scenario.Engine(engineId).QualificationMonths;
            line.QualificationPaidM = 0;
            return RuleResult.Done;
        }

        public void AdvanceQualification(CompanyState state, int month)
        {
            foreach (var def in _scenario.Engines)
            {
                var line = state.EngineLine(def.Id);
                if (line.Qualified || line.QualificationReadyMonth < 0)
                    continue;
                var share = def.QualificationCostM / def.QualificationMonths;
                _ledger.Post(state, LedgerCategory.Qualification, -share, def.Name + " qualification");
                line.QualificationPaidM += share;
                if (line.QualificationReadyMonth <= month + 1)
                {
                    line.Qualified = true;
                    var text = def.Name + " is qualified. It can go on a design from " + _calendar.MonthName(month + 1) +
                               ". Its first flight still carries first-flight risk.";
                    _news.Say(state, month, NewsSender.You, text);
                    _events.RaiseOn(state, _calendar.MonthTurnDay(month), CompanyEventType.QualificationDone, text, def.Id);
                }
            }
        }
    }
}
