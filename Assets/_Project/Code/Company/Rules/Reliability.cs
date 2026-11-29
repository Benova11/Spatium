using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Flight.StandIn;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>What can go wrong on a design: the first-time items against the company's heritage, and the routine parts.</summary>
    public interface IReliability
    {
        /// <summary>What is new on this sheet (paper <c>firstItems</c>), each with its chance, beat, part and cause.</summary>
        IReadOnlyList<FlightRisk> FirstTimeItems(HeritageState heritage, DesignSheet sheet);

        /// <summary>The routine parts of a proven design (paper <c>routineRisk</c>): each stage's engines, then the structure.</summary>
        IReadOnlyList<FlightRisk> RoutineParts(DesignSheet sheet);

        /// <summary>1 − Π(1 − p).</summary>
        double CombinedChance(IReadOnlyList<FlightRisk> risks);
    }

    public sealed class Reliability : IReliability
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignCostInputs _inputs;
        readonly ISheetMapper _mapper;

        public Reliability(ScenarioDefinition scenario, IDesignCostInputs inputs, ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public IReadOnlyList<FlightRisk> FirstTimeItems(HeritageState h, DesignSheet sheet)
        {
            var r = _scenario.Tunables.Reliability;
            var output = new List<FlightRisk>();
            foreach (var id in new[] { sheet.Booster.EngineId, sheet.Upper.EngineId })
            {
                if (h.FlownEngines.Contains(id) || output.Exists(o => o.EngineId == id))
                    continue;
                var e = _scenario.Engine(id);
                var onBooster = sheet.Booster.EngineId == id;
                output.Add(new FlightRisk("eng:" + id, e.Name + " engine: first flight ever", e.FirstFlightFailureChance, onBooster ? FlightBeat.Liftoff : FlightBeat.UpperBurn,
                    e.Name + " engine (stage " + (onBooster ? 1 : 2) + ")", new[] { e.FirstFlightCause }, id));
            }
            if (sheet.Booster.TankSteps > h.LongestBoosterTankSteps)
                output.Add(new FlightRisk("s1", "First stage stretched to " + Tonnes(sheet, 0, sheet.Booster.TankSteps) + " t (longest flown: " +
                                               Tonnes(sheet, 0, h.LongestBoosterTankSteps) + " t)", r.BoosterStretch, FlightBeat.MaxQ, "stretched first-stage tank",
                    new[] { "propellant sloshing in the longer tank starved an engine, which shut down" }, string.Empty));
            if (sheet.Upper.TankSteps > h.LongestUpperTankSteps)
                output.Add(new FlightRisk("s2", "Upper stage stretched to " + Tonnes(sheet, 1, sheet.Upper.TankSteps) + " t (longest flown: " +
                                               Tonnes(sheet, 1, h.LongestUpperTankSteps) + " t)", r.UpperStretch, FlightBeat.Staging, "stretched upper-stage tank",
                    new[] { "the longer tank wall buckled under the load at staging" }, string.Empty));
            if (h.FlownEngines.Contains(sheet.Booster.EngineId) && !Has(h.BoosterClusters, sheet.Booster))
                output.Add(new FlightRisk("n1", sheet.Booster.EngineCount + " " + _scenario.Engine(sheet.Booster.EngineId).Name + " engines on the first stage: new cluster",
                    r.BoosterNewCluster, FlightBeat.MaxQ, "first-stage engine cluster", new[] { "heat between the engines in the new cluster burned through a fuel line" },
                    string.Empty));
            if (h.FlownEngines.Contains(sheet.Upper.EngineId) && !Has(h.UpperArrangements, sheet.Upper))
                output.Add(new FlightRisk("n2", sheet.Upper.EngineCount + " " + _scenario.Engine(sheet.Upper.EngineId).Name + " on the upper stage: new arrangement",
                    r.UpperNewArrangement, FlightBeat.UpperBurn, "upper-stage engine mount", new[] { "the shutdown sequence for the new engine arrangement misfired" },
                    string.Empty));
            var fairing = _scenario.Fairing(sheet.FairingId);
            if (!h.FlownFairings.Contains(sheet.FairingId) && fairing.FirstFlightFailureChance > 0)
                output.Add(new FlightRisk("fairing:" + fairing.Id, fairing.Name + " nose cover: first flight", fairing.FirstFlightFailureChance, FlightBeat.Staging,
                    fairing.Name.ToLowerInvariant() + " nose cover", new[] { "one half did not separate, and the extra mass used up the reserve" }, string.Empty));
            return output;
        }

        public IReadOnlyList<FlightRisk> RoutineParts(DesignSheet sheet)
        {
            var e1 = _scenario.Engine(sheet.Booster.EngineId);
            var e2 = _scenario.Engine(sheet.Upper.EngineId);
            return new[]
            {
                new FlightRisk("routine:1", sheet.Booster.EngineCount + " x " + e1.Name + " (stage 1)", 1 - Math.Pow(1 - e1.RoutineFailureChance, sheet.Booster.EngineCount),
                    FlightBeat.MaxQ, e1.Name + " engine (stage 1)", e1.RoutineCauses, e1.Id),
                new FlightRisk("routine:2", sheet.Upper.EngineCount + " x " + e2.Name + " (upper stage)", 1 - Math.Pow(1 - e2.RoutineFailureChance, sheet.Upper.EngineCount),
                    FlightBeat.UpperBurn, e2.Name + " engine (stage 2)", e2.RoutineCauses, e2.Id),
                new FlightRisk("structure", "tanks, valves, avionics", _scenario.Tunables.Reliability.StructureFailureChance, FlightBeat.UpperBurn,
                    "upper-stage pressurisation valve", new[] { "a valve stuck open and the tank lost pressure" }, string.Empty),
            };
        }

        public double CombinedChance(IReadOnlyList<FlightRisk> risks)
        {
            double q = 1;
            for (var i = 0; i < risks.Count; i++)
                q *= 1 - risks[i].Chance;
            return 1 - q;
        }

        static bool Has(List<EngineArrangement> flown, StageDesign stage) =>
            flown.Exists(a => a.EngineId == stage.EngineId && a.Count == stage.EngineCount);

        string Tonnes(DesignSheet sheet, int stage, int steps)
        {
            var probe = sheet.Copy();
            if (stage == 0)
                probe.Booster.TankSteps = steps;
            else
                probe.Upper.TankSteps = steps;
            var kg = _inputs.Bill(_mapper.ToFlight(probe)).Stages[stage].PropellantKg;
            return (kg / 1000.0).ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>What a flight adds to the company's heritage (paper <c>fly</c>, "everything that flew past the point of its own risk is now flown").</summary>
    public interface IHeritage
    {
        void Record(HeritageState heritage, DesignSheet sheet, FlightResolution resolution);
    }

    public sealed class Heritage : IHeritage
    {
        public void Record(HeritageState h, DesignSheet sheet, FlightResolution resolution)
        {
            var failure = resolution.Failure;
            var failed = !resolution.Succeeded;
            var reached = resolution.Succeeded ? 99 : (int)failure.Beat;
            var e1 = sheet.Booster.EngineId;
            var e2 = sheet.Upper.EngineId;
            if (reached > 0 || (failed && failure.EngineId != e1))
                AddOnce(h.FlownEngines, e1);
            if (reached >= 1 && !(failed && failure.RiskKey == "s1"))
                h.LongestBoosterTankSteps = Math.Max(h.LongestBoosterTankSteps, sheet.Booster.TankSteps);
            if (reached >= 1 && !(failed && failure.RiskKey == "n1"))
                AddArrangement(h.BoosterClusters, sheet.Booster);
            if (reached >= 3 && !(failed && failure.RiskKey == "s2"))
                h.LongestUpperTankSteps = Math.Max(h.LongestUpperTankSteps, sheet.Upper.TankSteps);
            if (reached >= 3 && !(failed && failure.RiskKey == "fairing:" + sheet.FairingId))
                AddOnce(h.FlownFairings, sheet.FairingId);
            if (reached >= 4 || (reached == 3 && failed && failure.EngineId != e2))
                AddOnce(h.FlownEngines, e2);
            if (reached >= 4 && !(failed && failure.RiskKey == "n2"))
                AddArrangement(h.UpperArrangements, sheet.Upper);
        }

        static void AddOnce(List<string> list, string id)
        {
            if (!list.Contains(id))
                list.Add(id);
        }

        static void AddArrangement(List<EngineArrangement> list, StageDesign stage)
        {
            if (!list.Exists(a => a.EngineId == stage.EngineId && a.Count == stage.EngineCount))
                list.Add(new EngineArrangement { EngineId = stage.EngineId, Count = stage.EngineCount });
        }
    }
}
