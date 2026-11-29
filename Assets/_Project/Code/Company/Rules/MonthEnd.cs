using System;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The money of a month's end: fixed costs (and the second shift), qualification, income, interest on an overdraft.</summary>
    public interface ICompanyFinance
    {
        void SettleMonth(CompanyState state, int month);

        /// <summary>Fixed costs a month at the current shift pattern.</summary>
        double FixedCostsM(CompanyState state);
    }

    public sealed class CompanyFinance : ICompanyFinance
    {
        readonly ScenarioDefinition _scenario;
        readonly ILedger _ledger;
        readonly IEngineLines _engines;
        readonly IConstellationRules _constellation;

        public CompanyFinance(ScenarioDefinition scenario, ILedger ledger, IEngineLines engines, IConstellationRules constellation)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _constellation = constellation ?? throw new ArgumentNullException(nameof(constellation));
        }

        public double FixedCostsM(CompanyState state) =>
            _scenario.Tunables.Economy.MonthlyFixedM + (state.Factory.Shift == ShiftPattern.Double ? _scenario.Tunables.Factory.SecondShiftCostMPerMonth : 0);

        public void SettleMonth(CompanyState s, int month)
        {
            _ledger.Post(s, LedgerCategory.FixedCosts, -FixedCostsM(s), "fixed costs");
            _engines.AdvanceQualification(s, month);
            var band = _constellation.BandIncomeM(s);
            if (band > 0)
                _ledger.Post(s, LedgerCategory.SatelliteIncome, band, "band income");
            var trial = _constellation.TrialIncomeM(s);
            if (trial > 0)
                _ledger.Post(s, LedgerCategory.TrialIncome, trial, "trial income");
            if (s.CashM < 0)
                _ledger.Post(s, LedgerCategory.Interest, -(-s.CashM * _scenario.Tunables.Economy.MonthlyInterest), "interest");
        }
    }

    /// <summary>Ends the month (paper <c>endMonth</c>) and opens the next.</summary>
    public interface IMonthEnd
    {
        RuleResult EndMonth(CompanyState state);
    }

    /// <summary>
    /// The paper's order: route flights on the Manifest launch; the rival's own flights, its customers' flights, prize attempts and
    /// bids; your deadlines; money; the factory; then the new month (bankruptcy, year end, new jobs, the price cut) and the look-ahead.
    /// </summary>
    public sealed class MonthEnd : IMonthEnd
    {
        readonly IManifestDispatcher _dispatcher;
        readonly IRivalScript _rival;
        readonly IJobMarket _market;
        readonly ICompanyFinance _finance;
        readonly IFactory _factory;
        readonly IMonthStart _monthStart;

        public MonthEnd(IManifestDispatcher dispatcher, IRivalScript rival, IJobMarket market, ICompanyFinance finance, IFactory factory,
            IMonthStart monthStart)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _rival = rival ?? throw new ArgumentNullException(nameof(rival));
            _market = market ?? throw new ArgumentNullException(nameof(market));
            _finance = finance ?? throw new ArgumentNullException(nameof(finance));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _monthStart = monthStart ?? throw new ArgumentNullException(nameof(monthStart));
        }

        public RuleResult EndMonth(CompanyState s)
        {
            if (s.Questions.Count > 0)
                return RuleResult.Refused("Answer the open question first.");
            _dispatcher.LaunchRouteFlights(s);
            if (s.Questions.Count > 0)
                return RuleResult.Done;
            var m = s.Month;
            _rival.FlyOwnFlights(s, m);
            _rival.FlyCustomerFlights(s, m);
            _rival.AttemptPrizes(s, m);
            _rival.PlaceBids(s, m);
            _market.SettleDeadlines(s, m);
            _finance.SettleMonth(s, m);
            _factory.Advance(s);
            s.Month = m + 1;
            s.Pad.SlotsUsed = 0;
            _monthStart.Open(s, m);
            return RuleResult.Done;
        }
    }

    /// <summary>A new month opens: the bank's verdict, the year's end, new jobs, the price cut, and the look-ahead events.</summary>
    public interface IMonthStart
    {
        void Open(CompanyState state, int endedMonth);
    }

    public sealed class MonthStart : IMonthStart
    {
        readonly ScenarioDefinition _scenario;
        readonly IJobMarket _market;
        readonly INewsWire _news;
        readonly ICompanyEvents _events;
        readonly IManifest _manifest;
        readonly ILookahead _lookahead;
        readonly ICompanyCalendar _calendar;

        public MonthStart(ScenarioDefinition scenario, IJobMarket market, INewsWire news, ICompanyEvents events, IManifest manifest, ILookahead lookahead,
            ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _market = market ?? throw new ArgumentNullException(nameof(market));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _lookahead = lookahead ?? throw new ArgumentNullException(nameof(lookahead));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public void Open(CompanyState s, int endedMonth)
        {
            if (s.CashM < _scenario.Tunables.Economy.OverdraftFloorM)
            {
                s.Outcome = CompanyOutcome.Bankrupt;
                const string text = "The bank closed your credit line. The company stops here.";
                _news.Say(s, endedMonth, NewsSender.Market, text);
                _events.RaiseOn(s, _calendar.MonthEndDay(endedMonth), CompanyEventType.Bankrupt, text, string.Empty);
                return;
            }
            if (s.Month >= _calendar.MonthsInYear)
            {
                s.Outcome = CompanyOutcome.YearEnded;
                _events.RaiseOn(s, _calendar.MonthEndDay(_calendar.LastMonth), CompanyEventType.YearEnded, "December closes. The year is over.", string.Empty);
                return;
            }
            _market.OpenNewJobs(s);
            if (s.Month == _scenario.Tunables.Jobs.UndercutMonth)
                _market.AnnounceUndercut(s, endedMonth);
            _manifest.PlaceSignedJobs(s);
            _lookahead.Scan(s);
        }
    }
}
