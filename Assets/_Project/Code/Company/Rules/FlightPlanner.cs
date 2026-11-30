using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>A flight the player (or the Manifest) asks for: which design, where, which signed jobs, and what fills the spare room.</summary>
    public sealed class FlightOrder
    {
        public FlightOrder(string designId, string destinationId, IReadOnlyList<string> jobIds, SpareRoomUse spareRoom)
        {
            DesignId = designId ?? string.Empty;
            DestinationId = destinationId ?? string.Empty;
            JobIds = jobIds ?? Array.Empty<string>();
            SpareRoom = spareRoom;
        }

        public string DesignId { get; }
        public string DestinationId { get; }
        public IReadOnlyList<string> JobIds { get; }
        public SpareRoomUse SpareRoom { get; }
    }

    /// <summary>
    /// A flight worked out before it flies (paper <c>planFlight</c>): the load, the estimate, the cost and pay, its risks, and every
    /// reason it cannot fly yet, in plain words. A plan is a read model; flying it is <see cref="IFlightOperations"/>.
    /// </summary>
    public sealed class FlightPlan
    {
        public FlightPlan(FlightOrder order, IReadOnlyList<string> reasons, bool first, bool newBlock, int padSlots, IReadOnlyList<string> jobIds, int ownSatellites,
            double marketCargoKg, double payloadKg, double maxPayloadKg, FlightEstimate estimate, double costM, double satellitesCostM, double payM,
            IReadOnlyList<FlightRisk> firstTimeItems, double firstTimeChance, IReadOnlyList<FlightRisk> routineParts, double routineChance, double shortfallChance)
        {
            Order = order;
            Reasons = reasons;
            First = first;
            NewBlock = newBlock;
            PadSlots = padSlots;
            JobIds = jobIds;
            OwnSatellites = ownSatellites;
            MarketCargoKg = marketCargoKg;
            PayloadKg = payloadKg;
            MaxPayloadKg = maxPayloadKg;
            Estimate = estimate;
            CostM = costM;
            SatellitesCostM = satellitesCostM;
            PayM = payM;
            FirstTimeItems = firstTimeItems;
            FirstTimeChance = firstTimeChance;
            RoutineParts = routineParts;
            RoutineChance = routineChance;
            ShortfallChance = shortfallChance;
        }

        public FlightOrder Order { get; }
        public bool CanFly => Reasons.Count == 0;
        public IReadOnlyList<string> Reasons { get; }

        /// <summary>The first flight of this design's current block to this destination (it waits for the player's go on the Manifest).</summary>
        public bool First { get; }

        /// <summary>The block has proven nothing yet: its first flight takes the pad for the whole month.</summary>
        public bool NewBlock { get; }

        public int PadSlots { get; }

        /// <summary>The signed (or prize) jobs to this destination that go on it.</summary>
        public IReadOnlyList<string> JobIds { get; }

        public int OwnSatellites { get; }
        public double MarketCargoKg { get; }
        public double PayloadKg { get; }
        public double MaxPayloadKg { get; }
        public FlightEstimate Estimate { get; }

        /// <summary>The rocket's cost (without the satellites).</summary>
        public double CostM { get; }

        public double SatellitesCostM { get; }
        public double PayM { get; }
        public IReadOnlyList<FlightRisk> FirstTimeItems { get; }
        public double FirstTimeChance { get; }
        public IReadOnlyList<FlightRisk> RoutineParts { get; }
        public double RoutineChance { get; }
        public double ShortfallChance { get; }
    }

    public interface IFlightPlanner
    {
        FlightPlan Plan(CompanyState state, FlightOrder order);

        /// <summary>The nominal performance of a design carrying a payload to a destination, as a plan reads it (a scripted flight has no plan).</summary>
        FlightEstimate Nominal(CompanyState state, DesignState design, string destinationId, double payloadKg);
    }

    public sealed class FlightPlanner : IFlightPlanner
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;
        readonly IFlightCostModel _cost;
        readonly IReliability _reliability;
        readonly IEngineLinesQuery _engines;
        readonly ICompanyCalendar _calendar;

        public FlightPlanner(ScenarioDefinition scenario, IDesignPerformance performance, ISheetMapper mapper, IFlightCostModel cost, IReliability reliability,
            IEngineLinesQuery engines, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _reliability = reliability ?? throw new ArgumentNullException(nameof(reliability));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public FlightEstimate Nominal(CompanyState state, DesignState design, string destinationId, double payloadKg) =>
            _performance.Estimate(state, _mapper.ToFlight(design.Sheet), destinationId, payloadKg);

        public FlightPlan Plan(CompanyState s, FlightOrder order)
        {
            var why = new List<string>();
            if (!s.HasDesign(order.DesignId) || !_scenario.HasDestination(order.DestinationId))
            {
                why.Add("No rocket.");
                return new FlightPlan(order, why, false, false, 0, Array.Empty<string>(), 0, 0, 0, 0, null, 0, 0, 0, Array.Empty<FlightRisk>(), 0,
                    Array.Empty<FlightRisk>(), 0, 0);
            }
            var d = s.Design(order.DesignId);
            var dest = order.DestinationId;
            var t = _scenario.Tunables;
            var sheet = _mapper.ToFlight(d.Sheet);
            var first = !d.Proven.Contains(dest);

            var jobs = new List<string>();
            double jobMass = 0, jobPay = 0;
            var neededFairing = string.Empty;
            foreach (var id in order.JobIds)
            {
                if (!s.HasJob(id) || jobs.Contains(id))
                    continue;
                var j = s.Job(id);
                var def = _scenario.Job(id);
                if (def.DestinationId != dest || !(j.Status == JobStatus.Signed || (def.IsPrize && j.Status == JobStatus.Open)))
                    continue;
                jobs.Add(id);
                jobMass += def.PayloadKg;
                jobPay += j.PayM;
                if (FairingRank(def.FairingId) > FairingRank(d.Sheet.FairingId) && FairingRank(def.FairingId) > FairingRank(neededFairing))
                    neededFairing = def.FairingId;
            }

            var safeKg = _performance.PayloadWithMarginKg(s, sheet, dest, t.Fit.SafeMarginMs);
            var sats = 0;
            var c = s.Constellation;
            var satKg = _scenario.Constellation.Tunables.SatelliteMassKg;
            if ((order.SpareRoom == SpareRoomUse.OwnSatellites || order.SpareRoom == SpareRoomUse.SatellitesThenMarketCargo) && c.ShellId.Length > 0 &&
                _scenario.Constellation.Shell(c.ShellId).DestinationId == dest)
                sats = Math.Max(0, Math.Min((int)Math.Floor(Math.Max(0, safeKg - jobMass) / satKg), c.Target - c.Up));
            var mass = jobMass + sats * satKg;
            var market = 0.0;
            var marketDef = _scenario.MarketAt(dest);
            if ((order.SpareRoom == SpareRoomUse.MarketCargo || order.SpareRoom == SpareRoomUse.SatellitesThenMarketCargo) && !first && marketDef != null)
                market = Math.Max(0, Math.Min(Math.Max(0, marketDef.DemandKg - s.MarketDeliveredKg(dest)), safeKg - mass));
            mass += market;

            var capKg = _performance.MaxPayloadKg(s, sheet, dest);
            var estimate = _performance.Estimate(s, sheet, dest, mass);
            var standing = _performance.StandingOf(s, d, dest);
            var newBlock = d.Proven.Count == 0;
            var slots = first && newBlock ? t.Pad.FirstFlightSlots : t.Pad.RouteFlightSlots;

            if (s.Factory.RocketsReady < 1)
                why.Add("No rocket is ready in the factory.");
            if (t.Pad.SlotsPerMonth - s.Pad.SlotsUsed < slots)
                why.Add(slots == t.Pad.FirstFlightSlots
                    ? "The first flight of a new block needs the pad for the whole month, and the pad has already flown this month."
                    : "The pad is booked up this month.");
            if (d.ReadyMonth > s.Month)
                why.Add(d.Name + " Block " + d.Block + " is still being refitted (ready in " + _calendar.MonthName(d.ReadyMonth) + ").");
            if (d.StandDownMonth >= s.Month)
                why.Add(d.Name + " is standing down while the last failure is investigated.");
            foreach (var engineId in Distinct(d.Sheet.Booster.EngineId, d.Sheet.Upper.EngineId))
                if (_engines.IsGrounded(s, engineId, s.Month))
                    why.Add(_scenario.Engine(engineId).Name + " is grounded until the investigation ends (" +
                            _calendar.MonthName(Math.Min(_calendar.LastMonth, s.EngineLine(engineId).GroundedThroughMonth + 1)) + ").");
            foreach (var engineId in _engines.NeedingQualification(s, d.Sheet))
                why.Add("This needs " + _scenario.Engine(engineId).Name + ", which is not qualified yet.");
            if (neededFairing.Length > 0)
                why.Add("A payload needs the " + _scenario.Fairing(neededFairing).Name.ToLowerInvariant() + " nose cover.");
            if (mass <= 0)
                why.Add("Nothing to carry: pick a job, your own satellites or market cargo.");
            if (!estimate.ClearsLiftoffFloor)
                why.Add("Lift-off thrust-to-weight " + estimate.LiftoffThrustToWeight.ToString("0.00", CultureInfo.InvariantCulture) + " is below the floor of " +
                        estimate.LiftoffFloor.ToString("0.0#", CultureInfo.InvariantCulture) + ": the rocket would barely leave the pad.");
            // Money on a flight and the numbers it rests on: a flight may be planned on the estimate, but a block's first flight to an orbit
            // gets its go only when the proof is in (the proof is also the program it flies); a design the proof refused does not fly there.
            if (standing.Basis == PerformanceBasis.Refused)
                why.Add(d.Name + " Block " + d.Block + " cannot fly to " + _scenario.Destination(dest).Name.ToLowerInvariant() +
                        ": its proof found no way there. The design desk has the cause.");
            else if (first && standing.AwaitsProof)
                why.Add(d.Name + " Block " + d.Block + " is still being proven to " + _scenario.Destination(dest).Name.ToLowerInvariant() +
                        ": its first flight there waits for the proof.");
            if (estimate.SpeedToSpareMs < 0 && standing.Basis != PerformanceBasis.Refused)
                why.Add("Not enough push: " + CompanyMath.Round0(-estimate.SpeedToSpareMs).ToString(CultureInfo.InvariantCulture) + " m/s short even on a perfect day.");
            if (s.Month < _scenario.Destination(dest).OpenFromMonth)
                why.Add("No customer for that yet.");

            var satCost = sats * _scenario.Constellation.Tunables.SatelliteCostM;
            var pay = jobPay + (marketDef != null ? market * marketDef.PriceMPerKg : 0);
            var items = first ? _reliability.FirstTimeItems(s.Heritage, d.Sheet) : Array.Empty<FlightRisk>();
            var routine = _reliability.RoutineParts(d.Sheet);
            return new FlightPlan(order, why, first, newBlock, slots, jobs, sats, market, mass, capKg, estimate, _cost.Cost(s, d.Sheet).TotalM, satCost, pay,
                items, _reliability.CombinedChance(items), routine, _reliability.CombinedChance(routine), _performance.ShortfallChance(s, sheet, dest, mass));
        }

        /// <summary>Nose covers are listed smallest first: a payload fits any cover at or above its own.</summary>
        int FairingRank(string fairingId)
        {
            for (var i = 0; i < _scenario.Fairings.Count; i++)
                if (_scenario.Fairings[i].Id == fairingId)
                    return i;
            return -1;
        }

        static IEnumerable<string> Distinct(string a, string b)
        {
            yield return a;
            if (b != a)
                yield return b;
        }
    }
}
