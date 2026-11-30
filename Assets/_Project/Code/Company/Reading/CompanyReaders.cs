using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    /// <summary>The top bar: the company, the names, cash, net a month, the date (UX spec §14.1).</summary>
    public interface ICompanyOverviewReader
    {
        CompanyView Company();
    }

    public sealed class CompanyOverviewReader : ICompanyOverviewReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;
        readonly IConstellationQuery _constellation;
        readonly ICompanyFinance _finance;

        public CompanyOverviewReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar, IConstellationQuery constellation,
            ICompanyFinance finance)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _constellation = constellation ?? throw new ArgumentNullException(nameof(constellation));
            _finance = finance ?? throw new ArgumentNullException(nameof(finance));
        }

        public CompanyView Company()
        {
            var s = _source.Current;
            var n = _scenario.Names;
            return new CompanyView
            {
                Name = s.Identity.Name, Colour = s.Identity.Colour, Mark = s.Identity.Mark, LaunchSite = n.LaunchSite, LaunchSiteLatitudeDeg = n.LaunchSiteLatitudeDeg,
                ChiefEngineer = n.ChiefEngineer, Rival = n.Rival, RivalShortName = n.RivalShortName, RivalFounder = n.RivalFounder, CashM = s.CashM,
                NetMPerMonth = _constellation.BandIncomeM(s) + _constellation.TrialIncomeM(s) - _finance.FixedCostsM(s),
                OverdraftFloorM = _scenario.Tunables.Economy.OverdraftFloorM, Year = _calendar.Year, Today = _calendar.Today(s), YearStartDay = 0,
                YearEndDay = _calendar.DaysInYear - 1, Month = s.Month, Outcome = s.Outcome,
            };
        }
    }

    /// <summary>The factory and the pad (UX spec §14.2–3).</summary>
    public interface IFactoryAndPadReader
    {
        FactoryAndPadView FactoryAndPad();
    }

    public sealed class FactoryAndPadReader : IFactoryAndPadReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly IFactory _factory;
        readonly ICompanyCalendar _calendar;

        public FactoryAndPadReader(ScenarioDefinition scenario, ICompanyStateSource source, IFactory factory, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public FactoryAndPadView FactoryAndPad()
        {
            var s = _source.Current;
            var f = _scenario.Tunables.Factory;
            var pad = _scenario.Tunables.Pad;
            var rate = _factory.RocketsPerMonth(s);
            var months = s.Factory.Progress >= 1 ? 0 : (int)Math.Ceiling((1 - s.Factory.Progress) / rate - 1e-9);
            var full = s.Pad.SlotsUsed >= pad.SlotsPerMonth;
            return new FactoryAndPadView
            {
                RocketsReady = s.Factory.RocketsReady, Progress = s.Factory.Progress, RocketsPerMonth = rate,
                NextReadyDay = _calendar.MonthEndDay(Math.Min(_calendar.LastMonth, s.Month + Math.Max(0, months - 1))), ReadyRocketsRefittedOnBlockChange = true,
                OvertimeCostM = f.OvertimeCostM, OvertimeBoost = f.OvertimeBoost, OvertimeWorkedThisMonth = s.Factory.OvertimeMonth == s.Month, Shift = s.Factory.Shift,
                SecondShiftCostMPerMonth = f.SecondShiftCostMPerMonth, SecondShiftBoost = f.SecondShiftBoost, PadSlotsPerMonth = pad.SlotsPerMonth,
                PadSlotsUsed = s.Pad.SlotsUsed, PadFreeFromDay = full ? _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, s.Month + 1)) : _calendar.Today(s),
                PadBusyReason = full ? "The pad has flown all it can this month." : string.Empty, FirstFlightHoldsPadDays = pad.FirstFlightSlots * pad.DaysPerSlot,
                RouteFlightHoldsPadDays = pad.RouteFlightSlots * pad.DaysPerSlot,
            };
        }
    }

    /// <summary>The jobs board (UX spec §14.4–5).</summary>
    public interface IJobsBoardReader
    {
        /// <summary>Every job that has appeared (hidden ones are not shown), in scenario order.</summary>
        IReadOnlyList<JobView> Jobs();

        FitReadout FitFor(string jobId, string designId);
    }

    public sealed class JobsBoardReader : IJobsBoardReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;
        readonly IFitRules _fit;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;
        readonly IManifestQuery _manifest;

        public JobsBoardReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar, IFitRules fit, IDesignPerformance performance,
            ISheetMapper mapper, IManifestQuery manifest)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _fit = fit ?? throw new ArgumentNullException(nameof(fit));
        }

        public IReadOnlyList<JobView> Jobs()
        {
            var s = _source.Current;
            var t = _scenario.Tunables.Jobs;
            var list = new List<JobView>();
            foreach (var j in s.Jobs)
            {
                if (j.Status == JobStatus.Hidden)
                    continue;
                var def = _scenario.Job(j.JobId);
                var entry = s.Manifest.Find(e => e.JobIds.Contains(def.Id));
                var late = _manifest.FliesLate(s, j, out var flightMonth);
                var bidDay = j.RivalBidMonth >= 0 && !def.IsPrize ? _calendar.MonthEndDay(j.RivalBidMonth) : -1;
                list.Add(new JobView
                {
                    Id = def.Id, Title = def.Name, Customer = def.Customer, What = def.What, DestinationId = def.DestinationId,
                    DestinationName = _scenario.Destination(def.DestinationId).Name, Difficulty = _scenario.Destination(def.DestinationId).Difficulty,
                    PayloadKg = def.PayloadKg, FairingId = def.FairingId, PayM = j.PayM, DeadlineDay = _calendar.MonthEndDay(j.DeadlineMonth),
                    RivalBidDay = bidDay, RivalBidNear = j.Status == JobStatus.Open && bidDay >= 0 && bidDay - _calendar.Today(s) <= Lookahead.BidWarningDays,
                    RivalFlyDay = j.RivalFlyMonth >= 0 ? _calendar.MonthStartDay(j.RivalFlyMonth) : -1, Status = j.Status, Declined = j.Declined, IsPrize = def.IsPrize,
                    Rideshare = def.Rideshare, FollowOnOf = def.FollowOnOf, PenaltyM = CompanyMath.Round2(j.BasePayM * t.MissPenaltyFraction), BreakFeeM = t.BreakFeeM,
                    ReflightPayFraction = t.ReflightPayFraction, ReflightUsed = j.Reflown, ManifestEntryId = entry?.Id ?? string.Empty,
                    FliesLate = late, FliesAfterTheYear = flightMonth > _calendar.LastMonth,
                    FlightDay = entry == null || flightMonth < 0 ? -1
                        : flightMonth <= s.Month ? _calendar.Today(s) : _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, flightMonth)),
                    Fit = _fit.Fit(s, s.Designs[0], def.DestinationId, def.PayloadKg, def.FairingId),
                    CarriesKg = Math.Max(0, _performance.MaxPayloadKg(s, _mapper.ToFlight(s.Designs[0].Sheet), def.DestinationId)), Blurb = def.Blurb,
                });
            }
            return list;
        }

        public FitReadout FitFor(string jobId, string designId)
        {
            var s = _source.Current;
            var def = _scenario.Job(jobId);
            return _fit.Fit(s, s.Design(designId), def.DestinationId, def.PayloadKg, def.FairingId);
        }
    }

    /// <summary>The Manifest (UX spec §14.6).</summary>
    public interface IManifestReader
    {
        IReadOnlyList<ManifestRowView> Rows();
    }

    public sealed class ManifestReader : IManifestReader
    {
        readonly ICompanyStateSource _source;
        readonly IManifestQuery _manifest;
        readonly IFlightPlanner _planner;
        readonly ICompanyCalendar _calendar;

        public ManifestReader(ICompanyStateSource source, IManifestQuery manifest, IFlightPlanner planner, ICompanyCalendar calendar)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public IReadOnlyList<ManifestRowView> Rows()
        {
            var s = _source.Current;
            var rows = new List<ManifestRowView>();
            for (var i = 0; i < s.Manifest.Count; i++)
            {
                var e = s.Manifest[i];
                var plan = _planner.Plan(s, _manifest.OrderOf(e));
                var d = s.Design(e.DesignId);
                var month = _manifest.FlightMonth(s, i);
                var day = month <= s.Month ? _calendar.Today(s) : _calendar.MonthStartDay(Math.Min(_calendar.LastMonth, month));
                // The earliest deadline among the jobs it carries that it would miss (the row's amber words name that one).
                var lateJob = string.Empty;
                var due = int.MaxValue;
                foreach (var id in e.JobIds)
                {
                    var j = s.Job(id);
                    if (_manifest.FliesLate(s, j, out _) && j.DeadlineMonth < due)
                    {
                        due = j.DeadlineMonth;
                        lateJob = id;
                    }
                }
                rows.Add(new ManifestRowView
                {
                    EntryId = e.Id, Position = i + 1, DesignId = d.Id, DesignName = d.Name, Block = d.Block, DestinationId = e.DestinationId, EstimatedDay = day,
                    JobIds = plan.JobIds, OwnSatellites = plan.OwnSatellites, MarketCargoKg = plan.MarketCargoKg, PayloadKg = plan.PayloadKg, FirstFlight = plan.First,
                    LaunchesOnReady = !plan.First && e.Hold == ManifestHold.Active, Hold = e.Hold, SpareRoom = e.SpareRoom, CanFlyNow = plan.CanFly,
                    Reasons = plan.Reasons, Plan = plan, Late = lateJob.Length > 0, LateJobId = lateJob, FliesAfterTheYear = month > _calendar.LastMonth,
                    LateDeadlineDay = lateJob.Length > 0 ? _calendar.MonthEndDay(due) : -1,
                });
            }
            return rows;
        }
    }
}
