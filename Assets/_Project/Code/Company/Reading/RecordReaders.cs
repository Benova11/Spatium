using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    /// <summary>The rival as the screens see it (UX spec §14.17).</summary>
    public interface IRivalReader
    {
        IReadOnlyList<RivalFlightView> Flights();

        /// <summary>The scheduled flights it has not flown yet (its own on dates, and the customers' jobs it holds).</summary>
        IReadOnlyList<RivalFlightView> Scheduled();

        /// <summary>Jobs it has signed or delivered.</summary>
        IReadOnlyList<string> Signings();

        /// <summary>Its price per kg (k$/kg) from the year's start, with the step at its price cut.</summary>
        IReadOnlyList<PricePoint> PriceHistory();
    }

    public sealed class RivalReader : IRivalReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;

        public RivalReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public IReadOnlyList<RivalFlightView> Flights()
        {
            var list = new List<RivalFlightView>();
            foreach (var f in _source.Current.Rival.Flights)
                list.Add(new RivalFlightView
                {
                    Day = _calendar.MonthEndDay(f.Month), Label = f.Label, DestinationId = f.DestinationId, Kind = f.Kind, Succeeded = f.Succeeded, JobId = f.JobId,
                });
            return list;
        }

        public IReadOnlyList<RivalFlightView> Scheduled()
        {
            var s = _source.Current;
            var list = new List<RivalFlightView>();
            foreach (var o in _scenario.Rival.OwnFlights)
                if (o.Month >= s.Month && s.Month < _calendar.MonthsInYear)
                    list.Add(new RivalFlightView
                    {
                        Day = _calendar.MonthEndDay(o.Month), Label = o.Label, DestinationId = o.DestinationId,
                        Kind = o.TestsNewUpperStage ? RivalFlightKind.UpperStageTest : RivalFlightKind.Own, JobId = string.Empty,
                    });
            foreach (var j in s.Jobs)
                if (j.Status == JobStatus.RivalSigned && j.RivalFlyMonth >= s.Month && j.RivalFlyMonth <= _calendar.LastMonth)
                    list.Add(new RivalFlightView
                    {
                        Day = _calendar.MonthEndDay(j.RivalFlyMonth), Label = _scenario.Job(j.JobId).Name, DestinationId = _scenario.Job(j.JobId).DestinationId,
                        Kind = RivalFlightKind.Customer, JobId = j.JobId,
                    });
            return list;
        }

        public IReadOnlyList<string> Signings()
        {
            var list = new List<string>();
            foreach (var j in _source.Current.Jobs)
                if (j.Status == JobStatus.RivalSigned || j.Status == JobStatus.RivalDelivered)
                    list.Add(j.JobId);
            return list;
        }

        public IReadOnlyList<PricePoint> PriceHistory()
        {
            var s = _source.Current;
            var price = _scenario.Rival.PriceMPerKg * 1000.0;
            var list = new List<PricePoint> { new PricePoint { Day = 0, CostPerKg = price } };
            if (s.Rival.PriceCutMonth >= 0)
                list.Add(new PricePoint { Day = _calendar.MonthStartDay(s.Rival.PriceCutMonth), CostPerKg = price * (1 - _scenario.Tunables.Jobs.UndercutFraction) });
            return list;
        }
    }

    /// <summary>The Record and the year's summary (UX spec §14.18).</summary>
    public interface IRecordReader
    {
        /// <summary>Copies of the flight records (the Record's patches and report cards).</summary>
        IReadOnlyList<FlightRecord> Flights();

        IReadOnlyList<FirstRecord> Firsts();

        /// <summary>Your price per kg to low orbit at each flight, from the year's start: the stepped line.</summary>
        IReadOnlyList<PricePoint> CostPerKgHistory();

        IReadOnlyList<DecisionRecord> Decisions();

        YearSummary Summary();

        /// <summary>
        /// The year along its timeline, in day order: every flight of the company's and of the rival's on the day it flew, and each
        /// first on the day of the flight that achieved it.
        /// </summary>
        IReadOnlyList<RecordMarkView> Timeline();
    }

    public sealed class RecordReader : IRecordReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyStateCopier _copier;
        readonly IFlightCostModel _cost;
        readonly IEngineLinesQuery _engines;
        readonly IConstellationQuery _constellation;
        readonly ICompanyCalendar _calendar;

        public RecordReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyStateCopier copier, IFlightCostModel cost, IEngineLinesQuery engines,
            IConstellationQuery constellation, ICompanyCalendar calendar)
        {
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _constellation = constellation ?? throw new ArgumentNullException(nameof(constellation));
        }

        public IReadOnlyList<FlightRecord> Flights() => _copier.CopyOf(_source.Current.Flights);
        public IReadOnlyList<FirstRecord> Firsts() => _copier.CopyOf(_source.Current.Firsts);
        public IReadOnlyList<DecisionRecord> Decisions() => _copier.CopyOf(_source.Current.Decisions);

        public IReadOnlyList<PricePoint> CostPerKgHistory()
        {
            var s = _source.Current;
            var list = new List<PricePoint> { new PricePoint { Day = 0, CostPerKg = s.StartCostPerKgLowOrbit } };
            foreach (var f in s.Flights)
                if (f.CostPerKgLowOrbit > 0)
                    list.Add(new PricePoint { Day = f.DayOfYear, CostPerKg = f.CostPerKgLowOrbit });
            return list;
        }

        public IReadOnlyList<RecordMarkView> Timeline()
        {
            var s = _source.Current;
            var list = new List<RecordMarkView>();
            foreach (var f in s.Flights)
            {
                var names = new List<string>();
                foreach (var job in f.JobIds)
                    names.Add(_scenario.Job(job).Name);
                var own = s.Assets.Find(a => a.Id == f.OwnAssetId);
                if (own != null)
                    names.Add(own.Name);
                list.Add(new RecordMarkView
                {
                    Day = f.DayOfYear, Owner = Party.You, Kind = f.Succeeded ? RecordMarkKind.Flight : RecordMarkKind.FlightLost, FlightNumber = f.Number,
                    DestinationId = f.DestinationId, Subject = string.Join(" + ", names), Cause = f.Succeeded ? string.Empty : f.FailureCause,
                });
            }
            foreach (var f in s.Rival.Flights)
                list.Add(new RecordMarkView
                {
                    Day = _calendar.MonthEndDay(f.Month), Owner = Party.Rival, Kind = f.Succeeded ? RecordMarkKind.Flight : RecordMarkKind.FlightLost,
                    DestinationId = f.DestinationId, Subject = f.JobId.Length > 0 ? _scenario.Job(f.JobId).Name : f.Label, Cause = string.Empty,
                });
            foreach (var first in s.Firsts)
            {
                // A first stands on the day of the flight that made it. Yours is dated by its own event, raised as that flight is booked;
                // the rival flies at its month's end (as its flights are dated here — its event carries the day the month was closed on).
                var e = first.By == Party.You ? s.Events.Find(x => x.Type == CompanyEventType.FirstAchieved && x.Subject == first.DestinationId) : null;
                list.Add(new RecordMarkView
                {
                    Day = e != null ? e.DayOfYear : _calendar.MonthEndDay(first.Month), Owner = first.By, Kind = RecordMarkKind.First,
                    DestinationId = first.DestinationId, Subject = first.Label, Cause = string.Empty,
                });
            }
            // A stable order: by day, the lists' own order within one (List.Sort is not stable).
            for (var i = 1; i < list.Count; i++)
            {
                var x = list[i];
                var k = i - 1;
                while (k >= 0 && list[k].Day > x.Day)
                {
                    list[k + 1] = list[k];
                    k--;
                }
                list[k + 1] = x;
            }
            return list;
        }

        public YearSummary Summary()
        {
            var s = _source.Current;
            var won = new List<string>();
            var toRival = new List<string>();
            foreach (var j in s.Jobs)
            {
                if (j.DeliveredBy == Party.You)
                    won.Add(_scenario.Job(j.JobId).Name);
                if (j.DeliveredBy == Party.Rival)
                    toRival.Add(_scenario.Job(j.JobId).Name);
            }
            var ok = 0;
            var flights = 0;
            // Every flight the Record lists is a flight: the year's opening flight among them (the header's tally and the summary's are this one count).
            foreach (var f in s.Flights)
            {
                flights++;
                if (f.Succeeded)
                    ok++;
            }
            var yourFirsts = 0;
            foreach (var first in s.Firsts)
                if (first.By == Party.You)
                    yourFirsts++;
            double? best = null;
            foreach (var d in s.Designs)
            {
                if (_engines.NeedingQualification(s, d.Sheet).Count > 0)
                    continue;
                var c = _cost.CostPerKg(s, d.Sheet, _scenario.Destinations[0].Id);
                if (c.HasValue && (!best.HasValue || c.Value < best.Value))
                    best = c;
            }
            var totals = new List<KeyValuePair<LedgerCategory, double>>();
            foreach (LedgerCategory category in Enum.GetValues(typeof(LedgerCategory)))
            {
                double sum = 0;
                var any = false;
                foreach (var e in s.Ledger)
                    if (e.Category == category)
                    {
                        sum += e.AmountM;
                        any = true;
                    }
                if (any)
                    totals.Add(new KeyValuePair<LedgerCategory, double>(category, sum));
            }
            return new YearSummary
            {
                StartCashM = _scenario.Tunables.Economy.StartCashM, CashM = s.CashM, Outcome = s.Outcome, Flights = flights, Succeeded = ok, Lost = flights - ok,
                JobsWon = won, JobsToRival = toRival, Firsts = _copier.CopyOf(s.Firsts), StartCostPerKgLowOrbit = s.StartCostPerKgLowOrbit, BestCostPerKgLowOrbit = best,
                YourFirsts = yourFirsts, OwnSatellitesInOrbit = s.Assets.Count + s.Constellation.Up,
                OwnSatelliteIncomeMPerMonth = _constellation.BandIncomeM(s) + _constellation.TrialIncomeM(s),
                SatellitesUp = s.Constellation.Up, SatelliteIncomeMPerMonth = _constellation.BandIncomeM(s), RivalSuccesses = s.Rival.Successes,
                RivalFailures = s.Rival.Failures, LedgerTotals = totals,
            };
        }
    }

    /// <summary>The calendar strip: markers between two days (UX spec §2.6, the 60-day strip).</summary>
    public interface ITimelineReader
    {
        IReadOnlyList<TimelineMarker> Markers(int fromDay, int toDay);
    }

    public sealed class TimelineReader : ITimelineReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;
        readonly IManifestReader _manifest;
        readonly IRivalReader _rival;
        readonly IFactoryAndPadReader _factory;

        public TimelineReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar, IManifestReader manifest, IRivalReader rival,
            IFactoryAndPadReader factory)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _rival = rival ?? throw new ArgumentNullException(nameof(rival));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public IReadOnlyList<TimelineMarker> Markers(int fromDay, int toDay)
        {
            var s = _source.Current;
            var list = new List<TimelineMarker>();
            void Add(int day, Party owner, TimelineMarkerKind kind, string label, string subject)
            {
                if (day >= fromDay && day <= toDay)
                    list.Add(new TimelineMarker { Day = day, Owner = owner, Kind = kind, Label = label, Subject = subject });
            }
            foreach (var j in s.Jobs)
            {
                var def = _scenario.Job(j.JobId);
                if (j.Status == JobStatus.Signed)
                    Add(_calendar.MonthEndDay(j.DeadlineMonth), Party.You, TimelineMarkerKind.Deadline, def.Name + " due", def.Id);
                if (j.Status == JobStatus.Open && !def.IsPrize && j.RivalBidMonth >= 0)
                    Add(_calendar.MonthEndDay(j.RivalBidMonth), Party.Rival, TimelineMarkerKind.RivalBid, _scenario.Names.RivalShortName + " bids on " + def.Name, def.Id);
            }
            foreach (var f in _rival.Scheduled())
                Add(f.Day, Party.Rival, TimelineMarkerKind.RivalFlight, f.Label, f.JobId);
            foreach (var row in _manifest.Rows())
                Add(row.EstimatedDay, Party.You, TimelineMarkerKind.PlannedFlight, row.DesignName + " B" + row.Block + (row.FirstFlight ? " · first flight" : " · route flight"),
                    row.EntryId);
            var f2 = _factory.FactoryAndPad();
            Add(f2.NextReadyDay, Party.You, TimelineMarkerKind.FactoryRocket, "Factory: next rocket", string.Empty);
            foreach (var e in s.Engines)
                if (!e.Qualified && e.QualificationReadyMonth >= 0)
                    Add(_calendar.MonthEndDay(Math.Min(_calendar.LastMonth, e.QualificationReadyMonth - 1)), Party.You, TimelineMarkerKind.QualificationDone,
                        _scenario.Engine(e.EngineId).Name + " qualified", e.EngineId);
            foreach (var r in s.Flights)
                Add(r.DayOfYear, Party.You, TimelineMarkerKind.FlightFlown, "Flight " + r.Number, r.Number.ToString());
            list.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : a.Kind.CompareTo(b.Kind));
            return list;
        }
    }
}
