using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    /// <summary>Engine lines (UX spec §14.9).</summary>
    public interface IEngineLinesReader
    {
        IReadOnlyList<EngineLineView> Lines();
    }

    public sealed class EngineLinesReader : IEngineLinesReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly IEngineLinesQuery _engines;
        readonly ICompanyCalendar _calendar;

        public EngineLinesReader(ScenarioDefinition scenario, ICompanyStateSource source, IEngineLinesQuery engines, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public IReadOnlyList<EngineLineView> Lines()
        {
            var s = _source.Current;
            var list = new List<EngineLineView>();
            foreach (var def in _scenario.Engines)
            {
                var line = s.EngineLine(def.Id);
                var users = new List<string>();
                foreach (var d in s.Designs)
                    if (d.Sheet.Uses(def.Id))
                        users.Add(d.Id);
                var qualifying = !line.Qualified && line.QualificationReadyMonth >= 0;
                list.Add(new EngineLineView
                {
                    Id = def.Id, Name = def.Name, Kind = def.Kind, Blurb = def.Blurb, UpperStageOnly = def.UpperStageOnly, UnitsBuilt = line.UnitsBuilt,
                    NextUnitCostM = _engines.UnitCostM(def.Id, line.UnitsBuilt + 1), Failures = line.Failures, Qualified = line.Qualified, Qualifying = qualifying,
                    QualificationCostM = def.QualificationCostM, QualificationMonths = def.QualificationMonths, QualificationPaidM = line.QualificationPaidM,
                    QualifiedFromDay = qualifying ? _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, line.QualificationReadyMonth)) : -1,
                    GroundedThroughDay = line.GroundedThroughMonth >= s.Month ? _calendar.MonthEndDay(line.GroundedThroughMonth) : -1, DesignsUsing = users,
                });
            }
            return list;
        }
    }

    /// <summary>The news wire, the event stream with its stops, and the open questions (UX spec §14.13–14).</summary>
    public interface IEventsReader
    {
        IReadOnlyList<NewsView> News();

        /// <summary>Events numbered after <paramref name="afterNumber"/> (0 = all), in order.</summary>
        IReadOnlyList<CompanyEvent> EventsAfter(int afterNumber);

        IReadOnlyList<QuestionView> Questions();

        /// <summary>
        /// The newest <paramref name="most"/> notices among the events numbered after <paramref name="afterNumber"/>, newest first
        /// (UX spec §2.4): events whose kind notifies (<c>ICompanyEventTable.NoticeFrom</c>) and that did not stop the run — a stop is
        /// shown as a stop, not twice.
        /// </summary>
        IReadOnlyList<NoticeView> Notices(int afterNumber, int most);
    }

    public sealed class EventsReader : IEventsReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;
        readonly IQuestionQuery _questions;
        readonly ICompanyStateCopier _copier;
        readonly ICompanyEventTable _table;

        public EventsReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar, IQuestionQuery questions, ICompanyStateCopier copier,
            ICompanyEventTable table)
        {
            _table = table ?? throw new ArgumentNullException(nameof(table));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _questions = questions ?? throw new ArgumentNullException(nameof(questions));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
        }

        public IReadOnlyList<NewsView> News()
        {
            var list = new List<NewsView>();
            foreach (var n in _source.Current.News)
                list.Add(new NewsView { Day = _calendar.MonthStartDay(n.Month) + n.Day - 1, Sender = n.Sender, Text = n.Text });
            return list;
        }

        public IReadOnlyList<CompanyEvent> EventsAfter(int afterNumber)
        {
            var list = new List<CompanyEvent>();
            foreach (var e in _source.Current.Events)
                if (e.Number > afterNumber)
                    list.Add(_copier.CopyOf(e));
            return list;
        }

        public IReadOnlyList<NoticeView> Notices(int afterNumber, int most)
        {
            var list = new List<NoticeView>();
            var events = _source.Current.Events;
            for (var i = events.Count - 1; i >= 0 && list.Count < most; i--)
            {
                var e = events[i];
                if (e.Number <= afterNumber)
                    break;
                var from = _table.NoticeFrom(e.Type);
                if (from != Party.Nobody && !e.StopsByDefault)
                    list.Add(new NoticeView { Number = e.Number, From = from, Day = e.DayOfYear, Type = e.Type, Text = e.Text });
            }
            return list;
        }

        public IReadOnlyList<QuestionView> Questions()
        {
            var s = _source.Current;
            var t = _scenario.Tunables.Jobs;
            var list = new List<QuestionView>();
            foreach (var q in s.Questions)
            {
                var v = new QuestionView { Id = q.Id, Kind = q.Kind, EngineId = q.EngineId, JobId = q.JobId, Options = _questions.Options(q.Kind), ExpediteCostM = t.ExpediteCostM, BreakFeeM = t.BreakFeeM };
                // What each answer would do is the desk's to say (it applies the same figures); the reader only dates them.
                var preview = _questions.Preview(s, q);
                if (q.Kind == QuestionKind.ExpediteInvestigation)
                {
                    v.BackIfExpeditedDay = _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, preview.GroundedThroughIfExpedited + 1));
                    v.BackAtNormalPaceDay = _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, preview.GroundedThroughAtNormalPace + 1));
                }
                else
                {
                    v.MatchedPayM = preview.MatchedPayM;
                    v.PromisedDeadlineDay = _calendar.MonthEndDay(preview.PromisedDeadlineMonth);
                }
                list.Add(v);
            }
            return list;
        }
    }

    /// <summary>The constellation, assets and routes (UX spec §14.15–16).</summary>
    public interface INetworkReader
    {
        ConstellationView Constellation();
        ConstellationQuote Quote(string shellId, int satellites);
        IReadOnlyList<AssetView> Assets();
        IReadOnlyList<RouteView> Routes();
    }

    public sealed class NetworkReader : INetworkReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly IConstellationQuery _rules;
        readonly IFlightCostModel _cost;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;

        public NetworkReader(ScenarioDefinition scenario, ICompanyStateSource source, IConstellationQuery rules, IFlightCostModel cost, IDesignPerformance performance,
            ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public ConstellationView Constellation()
        {
            var s = _source.Current;
            var c = _scenario.Constellation;
            var shells = new List<ShellView>();
            foreach (var sh in c.Shells)
                shells.Add(new ShellView { Id = sh.Id, Name = sh.Name, InclinationDeg = sh.InclinationDeg, AltitudeKm = sh.AltitudeKm, DestinationId = sh.DestinationId, Description = sh.Description });
            return new ConstellationView
            {
                ShellId = s.Constellation.ShellId, Target = s.Constellation.Target, Up = s.Constellation.Up, ShellFixed = s.Constellation.Up > 0,
                MinimumForService = c.Tunables.MinimumForService, MaximumTarget = c.Tunables.MaximumTarget, SetupCostM = c.Tunables.SetupCostM,
                SatelliteCostM = c.Tunables.SatelliteCostM, SatelliteMassKg = c.Tunables.SatelliteMassKg, IncomeMPerMonth = _rules.BandIncomeM(s), Shells = shells,
            };
        }

        public ConstellationQuote Quote(string shellId, int n)
        {
            var c = _scenario.Constellation;
            var coverage = _rules.Coverage(shellId, n);
            var bands = new List<BandCoverageView>();
            for (var b = 0; b < c.Bands.Count; b++)
                bands.Add(new BandCoverageView
                {
                    BandId = c.Bands[b].Id, Name = c.Bands[b].Name, DemandMPerMonth = c.Bands[b].DemandMPerMonth, Coverage = coverage[b],
                    IncomeMPerMonth = n >= c.Tunables.MinimumForService ? c.Bands[b].DemandMPerMonth * coverage[b] : 0,
                });
            return new ConstellationQuote
            {
                ShellId = shellId, Satellites = n, Bands = bands, IncomeMPerMonth = _rules.IncomeMPerMonth(shellId, n),
                NextSatelliteAddsMPerMonth = _rules.IncomeMPerMonth(shellId, n + 1) - _rules.IncomeMPerMonth(shellId, n),
            };
        }

        public IReadOnlyList<AssetView> Assets()
        {
            var s = _source.Current;
            var list = new List<AssetView>();
            var trial = _rules.TrialIncomeM(s);
            foreach (var a in s.Assets)
                list.Add(new AssetView
                {
                    Owner = Party.You, Id = a.Id, Name = a.Name, DestinationId = a.DestinationId, ShellId = a.ShellId, InBand = a.JoinedBand, LaunchedMonth = a.LaunchedMonth,
                    IncomeMPerMonth = trial > 0 && !(a.JoinedBand && _rules.BandIncomeM(s) > 0) ? a.TrialIncomeMPerMonth : 0,
                });
            if (s.Constellation.Up > 0)
                list.Add(new AssetView
                {
                    Owner = Party.You, Id = "band", Name = s.Identity.Name + " band", DestinationId = _scenario.Constellation.Shell(s.Constellation.ShellId).DestinationId,
                    ShellId = s.Constellation.ShellId, InBand = true, IncomeMPerMonth = _rules.BandIncomeM(s),
                });
            foreach (var f in s.Rival.Flights)
                if (f.Succeeded)
                    list.Add(new AssetView
                    {
                        Owner = Party.Rival, Id = "rival-" + f.Month + "-" + f.Label, Name = f.JobId.Length > 0 ? _scenario.Job(f.JobId).Name : f.Label,
                        DestinationId = f.DestinationId, LaunchedMonth = f.Month,
                    });
            return list;
        }

        public IReadOnlyList<RouteView> Routes()
        {
            var s = _source.Current;
            var list = new List<RouteView>();
            foreach (var d in s.Designs)
                foreach (var dest in d.Proven)
                {
                    var flights = 0;
                    foreach (var f in s.Flights)
                        if (f.DesignId == d.Id && f.Block == d.Block && f.DestinationId == dest && f.Succeeded)
                            flights++;
                    var market = _scenario.MarketAt(dest);
                    list.Add(new RouteView
                    {
                        DesignId = d.Id, DesignName = d.Name, Block = d.Block, DestinationId = dest, CostPerKg = _cost.CostPerKg(s, d.Sheet, dest),
                        PayloadKg = _performance.MaxPayloadKg(s, _mapper.ToFlight(d.Sheet), dest), Flights = flights,
                        MarketRoomKg = market == null ? 0 : Math.Max(0, market.DemandKg - s.MarketDeliveredKg(dest)),
                    });
                }
            return list;
        }
    }
}
