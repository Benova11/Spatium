using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Random;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>Flies a planned flight through the flight contract and books the result.</summary>
    public interface IFlightOperations
    {
        /// <summary>Plan the order and, if it can fly, fly it now. Refused with the plan's reasons otherwise.</summary>
        RuleResult Fly(CompanyState state, FlightOrder order);

        /// <summary>The scenario's scripted opening flight: flown from its own fixed seed, paid for before the year.</summary>
        void FlyOpening(CompanyState state, OpeningFlightDefinition opening);
    }

    public sealed class FlightOperations : IFlightOperations
    {
        readonly IFlightPlanner _planner;
        readonly IFlightResolver _resolver;
        readonly IKeyedRandom _random;
        readonly ISheetMapper _mapper;
        readonly IFlightOutcome _outcome;
        readonly IReliability _reliability;
        readonly IRouteBook _routes;

        public FlightOperations(IFlightPlanner planner, IFlightResolver resolver, IKeyedRandom random, ISheetMapper mapper, IFlightOutcome outcome,
            IReliability reliability, IRouteBook routes)
        {
            _routes = routes ?? throw new ArgumentNullException(nameof(routes));
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
            _reliability = reliability ?? throw new ArgumentNullException(nameof(reliability));
        }

        public RuleResult Fly(CompanyState state, FlightOrder order)
        {
            var plan = _planner.Plan(state, order);
            if (!plan.CanFly)
                return RuleResult.Refused(plan.Reasons);
            var design = state.Design(order.DesignId);
            var seed = _random.SeedOf(state.Seed, "flight" + state.CommittedFlights.ToString(CultureInfo.InvariantCulture));
            state.CommittedFlights++;
            var request = new FlightRequest(_mapper.ToFlight(design.Sheet), order.DestinationId, plan.PayloadKg,
                new FlightRiskProfile(plan.FirstTimeItems, plan.RoutineParts), seed, plan.Estimate);
            var resolution = _resolver.Resolve(request);
            _outcome.Book(state, plan, resolution);
            if (resolution.Succeeded)
                _routes.Open(state, design, order.DestinationId);
            return RuleResult.Done;
        }

        public void FlyOpening(CompanyState state, OpeningFlightDefinition opening)
        {
            var design = state.Designs[0];
            var sheet = design.Sheet;
            // Seeded from the scenario's own stream key, not the player's seed, on purpose: the opening flight is the scenario's set piece
            // (OpeningFlightDefinition.StreamKey, chosen so that it succeeds) and every year, whatever its seed, opens on the same flight.
            var request = new FlightRequest(_mapper.ToFlight(sheet), opening.DestinationId, opening.PayloadKg,
                new FlightRiskProfile(Array.Empty<FlightRisk>(), _reliability.RoutineParts(sheet)), _random.SeedOf(opening.StreamKey, "opening"),
                _planner.Nominal(state, design, opening.DestinationId, opening.PayloadKg));
            _outcome.BookOpening(state, opening, _resolver.Resolve(request));
        }
    }

    /// <summary>Books a resolved flight: money, the factory and pad, engine units, heritage, jobs, grounding, the record and the news (the route is <see cref="IRouteBook"/>'s).</summary>
    public interface IFlightOutcome
    {
        void Book(CompanyState state, FlightPlan plan, FlightResolution resolution);
        void BookOpening(CompanyState state, OpeningFlightDefinition opening, FlightResolution resolution);
    }

    public sealed class FlightOutcome : IFlightOutcome
    {
        readonly ScenarioDefinition _scenario;
        readonly ILedger _ledger;
        readonly INewsWire _news;
        readonly IHeritage _heritage;
        readonly IFlightRecords _records;
        readonly IQuestionDesk _questions;
        readonly ICompanyCalendar _calendar;

        public FlightOutcome(ScenarioDefinition scenario, ILedger ledger, INewsWire news, IHeritage heritage, IFlightRecords records, IQuestionDesk questions,
            ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _heritage = heritage ?? throw new ArgumentNullException(nameof(heritage));
            _records = records ?? throw new ArgumentNullException(nameof(records));
            _questions = questions ?? throw new ArgumentNullException(nameof(questions));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public void Book(CompanyState s, FlightPlan plan, FlightResolution res)
        {
            var d = s.Design(plan.Order.DesignId);
            var sheet = d.Sheet;
            var dest = plan.Order.DestinationId;
            var label = d.Name + " B" + d.Block;
            var day = _calendar.Today(s);
            var number = s.Flights.Count + 1;
            var costPerKg = _records.CostPerKgLowOrbit(s, sheet);

            _ledger.Post(s, LedgerCategory.FlightCost, -plan.CostM, label + " flight " + number);
            if (plan.SatellitesCostM > 0)
                _ledger.Post(s, LedgerCategory.SatelliteCost, -plan.SatellitesCostM, plan.OwnSatellites + " satellites");
            s.Factory.RocketsReady -= 1;
            AddUnits(s, sheet.Booster);
            AddUnits(s, sheet.Upper);
            d.Flights++;
            if (!res.Succeeded)
                d.Failures++;
            _heritage.Record(s.Heritage, sheet, res);

            var news = new List<string>();
            var paid = 0.0;
            if (res.Succeeded)
            {
                var names = new List<string>();
                foreach (var id in plan.JobIds)
                {
                    var j = s.Job(id);
                    var def = _scenario.Job(id);
                    j.Status = JobStatus.Delivered;
                    j.DeliveredBy = Party.You;
                    j.DoneMonth = s.Month;
                    paid += j.PayM;
                    _ledger.Post(s, LedgerCategory.JobIncome, j.PayM, def.Name);
                    names.Add(def.Name);
                }
                if (plan.MarketCargoKg > 0)
                {
                    var mp = plan.MarketCargoKg * _scenario.MarketAt(dest).PriceMPerKg;
                    paid += mp;
                    _ledger.Post(s, LedgerCategory.MarketIncome, mp, "market cargo to " + _scenario.Destination(dest).Name.ToLowerInvariant());
                    s.MarketRecord(dest).DeliveredKg += plan.MarketCargoKg;
                }
                if (plan.OwnSatellites > 0)
                    s.Constellation.Up += plan.OwnSatellites;
                news.Add(label + " reached " + _scenario.Destination(dest).Name.ToLowerInvariant() + (names.Count > 0 ? " with " + string.Join(" and ", names) : "") + ".");
                _records.ClaimFirst(s, dest, Party.You, names.Count > 0 ? names[0] : label);
            }
            else
            {
                BookLoss(s, plan, res, d, label, news);
            }

            _records.Add(s, new FlightRecord
            {
                Number = number, Origin = FlightOrigin.Company, Month = s.Month, DayOfYear = day, DesignId = d.Id, DesignName = d.Name, Block = d.Block,
                Sheet = sheet.Copy(), DestinationId = dest, First = plan.First, JobIds = new List<string>(plan.JobIds), OwnSatellites = plan.OwnSatellites,
                MarketCargoKg = plan.MarketCargoKg, PayloadKg = plan.PayloadKg, CostM = plan.CostM + plan.SatellitesCostM, PaidM = paid,
                FirstTimeItems = Labels(plan.FirstTimeItems), CostPerKgLowOrbit = costPerKg,
            }, res);
            foreach (var line in news)
                _news.Say(s, s.Month, NewsSender.You, line);
            // Last: the pad's slots move today's date on, and everything this flight raised (a first, a grounding question) is dated the flight's day.
            s.Pad.SlotsUsed += plan.PadSlots;
        }

        void BookLoss(CompanyState s, FlightPlan plan, FlightResolution res, DesignState d, string label, List<string> news)
        {
            var jt = _scenario.Tunables.Jobs;
            var f = res.Failure;
            foreach (var id in plan.JobIds)
            {
                var def = _scenario.Job(id);
                if (def.IsPrize)
                    continue;
                var j = s.Job(id);
                if (!j.Reflown && j.DeadlineMonth >= s.Month)
                {
                    j.Reflown = true;
                    j.PayM = CompanyMath.Round2(j.PayM * jt.ReflightPayFraction);
                    j.DeadlineMonth = Math.Min(_calendar.LastMonth, Math.Max(j.DeadlineMonth, s.Month + jt.ReflightExtraMonths));
                    news.Add(Capital(def.Customer) + " has a spare satellite and will re-fly with you at " +
                             CompanyMath.Round0(jt.ReflightPayFraction * 100).ToString(CultureInfo.InvariantCulture) + " % of the price, by the end of " +
                             _calendar.MonthName(j.DeadlineMonth) + ".");
                }
                else
                {
                    j.Status = JobStatus.Lost;
                    j.DeliveredBy = Party.Nobody;
                    news.Add(Capital(def.Customer) + " has gone elsewhere.");
                }
            }
            if (f.EngineId.Length > 0)
            {
                var line = s.EngineLine(f.EngineId);
                line.GroundedThroughMonth = s.Month + _scenario.Tunables.Reliability.GroundingMonths;
                line.Failures++;
                var users = new List<string>();
                foreach (var x in s.Designs)
                    if (x.Sheet.Uses(f.EngineId))
                        users.Add(x.Name);
                news.Add("Every rocket with " + _scenario.Engine(f.EngineId).Name + " engines is grounded until the end of " +
                         _calendar.MonthName(Math.Min(_calendar.LastMonth, line.GroundedThroughMonth)) + " (" + string.Join(", ", users) + ").");
                _questions.Raise(s, QuestionKind.ExpediteInvestigation, f.EngineId, string.Empty);
            }
            else if (f.Kind != FlightFailureKind.Shortfall)
            {
                d.StandDownMonth = s.Month;
                news.Add(d.Name + " stands down for the rest of the month.");
            }
            news.Add(label + " was lost: " + f.Part + ", " + f.Cause + ".");
        }

        public void BookOpening(CompanyState s, OpeningFlightDefinition opening, FlightResolution res)
        {
            var d = s.Designs[0];
            var dest = opening.DestinationId;
            if (res.Succeeded)
                s.Assets.Add(new OwnAsset
                {
                    Id = opening.AssetId, Name = opening.AssetName, ShellId = opening.ShellId, DestinationId = dest, TrialIncomeMPerMonth = opening.TrialIncomeMPerMonth,
                    LaunchedMonth = s.Month,
                });
            _records.Add(s, new FlightRecord
            {
                Number = s.Flights.Count + 1, Origin = FlightOrigin.Opening, Month = s.Month, DayOfYear = _calendar.Today(s), DesignId = d.Id, DesignName = d.Name,
                Block = d.Block, Sheet = d.Sheet.Copy(), DestinationId = dest, First = false, OwnAssetId = opening.AssetId, PayloadKg = opening.PayloadKg,
                CostPerKgLowOrbit = _records.CostPerKgLowOrbit(s, d.Sheet),
            }, res);
            _news.Say(s, s.Month, NewsSender.You, res.Succeeded
                ? d.Name + " B" + d.Block + " put " + opening.AssetName + " in " + _scenario.Destination(dest).Name.ToLowerInvariant() + ". It earns " +
                  opening.TrialIncomeMPerMonth.ToString("0.0", CultureInfo.InvariantCulture) + " M a month on its trial contract."
                : d.Name + " B" + d.Block + " was lost with " + opening.AssetName + ": " + res.Failure.Part + ", " + res.Failure.Cause + ".");
        }

        void AddUnits(CompanyState s, StageDesign stage) => s.EngineLine(stage.EngineId).UnitsBuilt += stage.EngineCount;

        static List<string> Labels(IReadOnlyList<FlightRisk> items)
        {
            var list = new List<string>(items.Count);
            foreach (var i in items)
                list.Add(i.Label);
            return list;
        }

        static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
