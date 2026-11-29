using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The factory: a rocket every two months on its own; overtime and a second shift make it faster.</summary>
    public interface IFactory
    {
        double RocketsPerMonth(CompanyState state);

        /// <summary>Pay for overtime: progress jumps by the overtime boost (once a month).</summary>
        RuleResult Overtime(CompanyState state);

        RuleResult SetShift(CompanyState state, ShiftPattern shift);

        /// <summary>Month end: this month's progress; returns the rockets finished.</summary>
        int Advance(CompanyState state);
    }

    public sealed class Factory : IFactory
    {
        readonly FactoryTunables _t;
        readonly ILedger _ledger;

        public Factory(ScenarioDefinition scenario, ILedger ledger)
        {
            _t = (scenario ?? throw new ArgumentNullException(nameof(scenario))).Tunables.Factory;
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        }

        public double RocketsPerMonth(CompanyState state) => _t.RocketsPerMonth + (state.Factory.Shift == ShiftPattern.Double ? _t.SecondShiftBoost : 0);

        public RuleResult Overtime(CompanyState state)
        {
            var f = state.Factory;
            if (f.OvertimeMonth == state.Month)
                return RuleResult.Refused("Already on overtime this month.");
            f.OvertimeMonth = state.Month;
            _ledger.Post(state, LedgerCategory.Overtime, -_t.OvertimeCostM, "overtime");
            f.Progress += _t.OvertimeBoost;
            if (f.Progress >= 1)
            {
                f.Progress -= 1;
                f.RocketsReady += 1;
                f.LastBuiltMonth = state.Month;
            }
            return RuleResult.Done;
        }

        public RuleResult SetShift(CompanyState state, ShiftPattern shift)
        {
            if (state.Factory.Shift == shift)
                return RuleResult.Refused(shift == ShiftPattern.Double ? "The second shift is already working." : "There is no second shift to stop.");
            state.Factory.Shift = shift;
            return RuleResult.Done;
        }

        public int Advance(CompanyState state)
        {
            var f = state.Factory;
            f.Progress += RocketsPerMonth(state);
            var built = 0;
            while (f.Progress >= 1)
            {
                f.Progress -= 1;
                f.RocketsReady += 1;
                f.LastBuiltMonth = state.Month;
                built++;
            }
            return built;
        }
    }

    /// <summary>The constellation's figures: coverage with saturation and income. Changes nothing (what a read model is given).</summary>
    public interface IConstellationQuery
    {
        /// <summary>Income a month of <paramref name="satellites"/> on a shell (0 below the minimum for service).</summary>
        double IncomeMPerMonth(string shellId, int satellites);

        /// <summary>Coverage of each band (scenario order), 0–1.</summary>
        IReadOnlyList<double> Coverage(string shellId, int satellites);

        /// <summary>This month's income from the band (own assets that joined it count towards it).</summary>
        double BandIncomeM(CompanyState state);

        /// <summary>This month's trial income from own assets not earning as part of a band.</summary>
        double TrialIncomeM(CompanyState state);
    }

    /// <summary>The constellation: its figures (<see cref="IConstellationQuery"/>) and setting up the band.</summary>
    public interface IConstellationRules : IConstellationQuery
    {
        /// <summary>Choose the shell and target count; pays the ground stations the first time. Fixed once a satellite is up.</summary>
        RuleResult SetUp(CompanyState state, string shellId, int target);
    }

    public sealed class ConstellationRules : IConstellationRules
    {
        readonly ConstellationDefinition _c;
        readonly ILedger _ledger;

        public ConstellationRules(ScenarioDefinition scenario, ILedger ledger)
        {
            _c = (scenario ?? throw new ArgumentNullException(nameof(scenario))).Constellation;
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        }

        public double IncomeMPerMonth(string shellId, int n)
        {
            if (n < _c.Tunables.MinimumForService || !_c.HasShell(shellId))
                return 0;
            var shell = _c.Shell(shellId);
            double total = 0;
            for (var b = 0; b < _c.Bands.Count; b++)
                total += _c.Bands[b].DemandMPerMonth * (1 - Math.Exp(-shell.CoverageRates[b] * n));
            return total;
        }

        public IReadOnlyList<double> Coverage(string shellId, int n)
        {
            var shell = _c.Shell(shellId);
            var list = new double[_c.Bands.Count];
            for (var b = 0; b < list.Length; b++)
                list[b] = 1 - Math.Exp(-shell.CoverageRates[b] * n);
            return list;
        }

        public RuleResult SetUp(CompanyState state, string shellId, int target)
        {
            if (!_c.HasShell(shellId))
                return RuleResult.Refused("There is no such orbit.");
            var band = state.Constellation;
            if (band.Up > 0)
                return RuleResult.Refused("Satellites are already up: the orbit is fixed for this year.");
            if (band.ShellId.Length == 0)
                _ledger.Post(state, LedgerCategory.GroundStations, -_c.Tunables.SetupCostM, "ground stations");
            band.ShellId = shellId;
            band.Target = Math.Max(_c.Tunables.MinimumForService, Math.Min(_c.Tunables.MaximumTarget, target));
            foreach (var asset in state.Assets)
                asset.JoinedBand = asset.ShellId == shellId;
            return RuleResult.Done;
        }

        public double BandIncomeM(CompanyState state)
        {
            var band = state.Constellation;
            if (band.ShellId.Length == 0 || band.Up <= 0)
                return 0;
            var joined = 0;
            foreach (var a in state.Assets)
                if (a.JoinedBand)
                    joined++;
            return IncomeMPerMonth(band.ShellId, band.Up + joined);
        }

        public double TrialIncomeM(CompanyState state)
        {
            var bandEarns = BandIncomeM(state) > 0;
            double trial = 0;
            foreach (var a in state.Assets)
                if (!(a.JoinedBand && bandEarns))
                    trial += a.TrialIncomeMPerMonth;
            return trial;
        }
    }
}
