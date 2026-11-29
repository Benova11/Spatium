using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Scenarios
{
    /// <summary>Where a game's scenario comes from. Sprint 8 can map ScriptableObjects into a <see cref="ScenarioDefinition"/> behind this.</summary>
    public interface IScenarioSource
    {
        ScenarioDefinition Load();
    }

    /// <summary>
    /// Year one as the prototype plays it: the paper game's economy (<see cref="YearOneContent"/>) with the UX spec's decisions
    /// (2026-11-29, <c>docs/ux/2026-11-29-year-one.md</c>): no Moon-probe prize (a); the scripted opening flight with Relay-1 and its
    /// trial income (b); the names table (e).
    /// </summary>
    public sealed class YearOneScenario : IScenarioSource
    {
        public ScenarioDefinition Load()
        {
            var names = new ScenarioNames("Saltmarsh Launch", "Sable Point", 35.0, "Ines Varga", "Kestrel Orbital", "Kestrel", "Mara Ilves", "Talon", 2031);
            var opening = new OpeningFlightDefinition("relay-1", "Relay-1", "leo", "mid", 80, 0.6, "opening-relay-1",
                "Your own small relay satellite, a lone demonstrator on a trial contract.");
            return YearOneContent.Build("year-one", names, includeMoonPrize: false, opening);
        }
    }

    /// <summary>
    /// The paper game exactly (<c>tools/paper/year-one.html</c>): the Moon probe prize, no opening flight, the paper's founder name.
    /// The reference the port is measured against.
    /// </summary>
    public sealed class PaperYearOneScenario : IScenarioSource
    {
        public ScenarioDefinition Load()
        {
            var names = new ScenarioNames("Your company", "your site", 35.0, "the chief engineer", "Kestrel Orbital", "Kestrel", "Ilse Marr", "Talon", 2031);
            return YearOneContent.Build("paper-year-one", names, includeMoonPrize: true, null);
        }
    }

    /// <summary>The year-one content and tunables shared by both scenarios: every number of the paper game's <c>T</c>, <c>ENGINES</c>, <c>JOB_DEFS</c>, <c>RIVAL</c>, <c>BANDS</c>, <c>SHELLS</c>.</summary>
    static class YearOneContent
    {
        const double PerTonne = 1.0 / 1000.0;

        public static ScenarioDefinition Build(string id, ScenarioNames names, bool includeMoonPrize, OpeningFlightDefinition opening)
        {
            var tunables = new CompanyTunables(
                new EconomyTunables(startCashM: 20, monthlyFixedM: 1.3, overdraftFloorM: -15, monthlyInterest: 0.03, fixedPerFlightM: 1.0, learningRate: 0.85,
                    tankCostMPerKgByStage: new[] { 0.025 * PerTonne, 0.06 * PerTonne }),
                new FactoryTunables(rocketsPerMonth: 0.5, startProgress: 0.2, startReady: 1, overtimeCostM: 2.5, overtimeBoost: 0.5,
                    secondShiftCostMPerMonth: 0.6, secondShiftBoost: 0.35),
                new PadTunables(slotsPerMonth: 2, firstFlightSlots: 2, routeFlightSlots: 1, daysPerSlot: 14),
                new DesignTunables(boosterMaxTankSteps: 12, upperMaxTankSteps: 10, boosterMaxEngines: 9, upperMaxEngines: 3, blockBaseM: 0.8,
                    blockPerFieldM: 0.4, engineSwapM: 2.0, variantToolingM: 1.5, maxDesigns: 3, refitWeeks: 2, refitWeeksNewCount: 3, refitWeeksNewEngine: 4,
                    refitMonths: 0, refitMonthsNewCount: 0, refitMonthsNewEngine: 0),
                new ReliabilityTunables(structureFailureChance: 0.004, boosterStretch: 0.02, upperStretch: 0.02, boosterNewCluster: 0.025,
                    upperNewArrangement: 0.02, groundingMonths: 1),
                new JobTunables(reflightPayFraction: 0.75, reflightExtraMonths: 2, missPenaltyFraction: 0.2, expediteCostM: 2, undercutFraction: 0.2,
                    undercutMonth: 4, breakFeeM: 1.0),
                new ChiefEngineerTunables(boosterMinTankSteps: 2, candidateMinMarginMs: 40, cheapMinMarginMs: 60, reliableMinMarginMs: 150,
                    cheapChangeDivisor: 3, reliableRiskWeight: 100, reliableChangeWeight: 0.2, reliableFlightCostWeight: 0.05, reliableMarginCapMs: 300,
                    reliableMarginDivisor: 100, capableCostFactor: 1.6, capableCostAddM: 4, capableMeasure: CapableMeasure.PayloadOrSpeedToSpareAtTheTop),
                new FitTunables(safeMarginMs: 110));

            var destinations = new[]
            {
                new DestinationDefinition("leo", "Low orbit", "A circular orbit about 550 km up. Getting there takes about 9.4 km/s of speed change.", "easy", 0, "polar"),
                new DestinationDefinition("polar", "Polar orbit",
                    "An orbit over both poles, 600 km up. Your site cannot borrow the Earth's spin: about 0.4 km/s more than low orbit.", "costly from your site", 0, "high"),
                new DestinationDefinition("high", "High orbit", "A transfer orbit that climbs to 36 000 km, where communications satellites live.", "a long climb", 0, "moon"),
                new DestinationDefinition("moon", "Moon transfer", "A path that reaches the Moon in about four days.", "beyond Earth orbit",
                    includeMoonPrize ? 6 : 12, "moon"),
            };

            var engines = new[]
            {
                new EngineDefinition("torch", "Torch", "gas-generator kerosene", upperStageOnly: false, firstUnitCostM: 1.30, routineFailureChance: 0.003,
                    unitsBuiltAtStart: 24, qualifiedAtStart: true, qualificationCostM: 0, qualificationMonths: 0, firstFlightFailureChance: 0, firstFlightCause: "",
                    routineCauses: new[] { "a turbopump bearing wore through", "a gas-generator valve stuck half open", "an igniter cable chafed through" },
                    blurb: "Your workhorse. Simple and cheap, 24 built so far. The least efficient of the three."),
                new EngineDefinition("hal", "Halcyon", "staged-combustion kerosene", false, 1.60, 0.005, 0, false, 9, 3, 0.08,
                    "a turbopump seal leaked and the engine shut itself down",
                    new[] { "a preburner ran hot and the engine shut down", "a turbopump seal leaked" },
                    "About 6 % more push per kilogram of fuel, and more thrust. New: 9 M and 3 months to qualify."),
                new EngineDefinition("vela", "Vela", "vacuum upper-stage kerosene", true, 1.20, 0.004, 0, false, 6, 3, 0.06, "it failed to ignite in vacuum",
                    new[] { "the nozzle extension cracked", "an ignition valve failed to open" },
                    "A small engine with a very large nozzle, for the upper stage only. A second engine line: 6 M and 3 months to qualify."),
            };

            var fairings = new[]
            {
                new FairingDefinition("std", "Standard", 0.30, 0, flownAtStart: true, "Standard nose cover, 2.4 m."),
                new FairingDefinition("wide", "Wide", 0.50, 0.03, flownAtStart: false, "Wide nose cover, 3.0 m."),
            };

            var rival = names.RivalShortName;
            var jobs = new List<JobDefinition>
            {
                new JobDefinition("lattice1", "Lattice swarm", "Lattice Networks", "12 small data satellites", "leo", 900, "std", 10, 0, 1, 0, false, -1, "", false,
                    "Easy. Your rocket does this today with room to spare. Pays little."),
                new JobDefinition("meridian", "Meridian imaging satellite", "Meridian Earthwatch", "one Earth-imaging satellite", "polar", 1150, "std", 18, 0, 3, 1, false, -1,
                    "", false, "Polar orbit. Your site's latitude makes this expensive: your rocket only just reaches it with this load."),
                new JobDefinition("halo", "Halo-7 comsat", "Halo Telecom", "a small communications satellite", "high", 600, "wide", 28, 0, 3, 1, false, -1, "", false,
                    "High orbit, and a wide nose cover. Beyond your rocket: it needs a much better upper stage."),
                new JobDefinition("ride", "Polar rideshare", "four university and start-up teams", "four small satellites", "polar", 400, "std", 7, 3, 8, 5, false, -1, "",
                    true, "Small, and it can share a flight with another polar payload if the rocket has room."),
                new JobDefinition("weather", "Weather satellite", "the national weather service", "a polar weather satellite", "polar", 1400, "std", 22, 4, 9, 6, false, -1,
                    "", false, "Heavier than anything you have put in polar orbit."),
                new JobDefinition("lattice2", "Lattice swarm, batch 2", "Lattice Networks", "15 small data satellites", "leo", 1200, "std", 12, 5, 8, 7, false, -1,
                    "lattice1", false, "A repeat customer. They go back to whoever flew batch 1."),
            };
            if (includeMoonPrize)
                jobs.Add(new JobDefinition("probe", "First private probe to the Moon", "the national science foundation (prize)", "a small lunar probe", "moon", 350, "wide",
                    28, 6, 11, -1, true, 10, "", false,
                    "A prize for the first company to send a probe to the Moon. No contract: the first to fly it wins. " + rival + " has announced an attempt in November."));

            var surname = LastWord(names.RivalFounder);
            var quotes = new RivalQuotes(
                names.RivalFounder + ", " + rival + " founder: \"Three good jobs on the table. We will take whatever is left.\"",
                new[] { surname + ": \"Thank you for leaving it for us.\"", surname + ": \"We were hoping nobody would bid.\"", surname + ": \"Another one for the " + names.RivalRocket + ".\"" },
                surname + ": \"We will find it, fix it and fly.\"",
                surname + ": \"Launch should not cost what it costs. We are proving it.\"");
            var rivalDef = new RivalDefinition(
                new[] { new RivalReach("leo", 2200, false), new RivalReach("polar", 1600, false), new RivalReach("high", 900, true) },
                newUpperStageMonth: 7, upperStageRetryMonths: 3, failureChance: 0.12, prizeAttemptFailureChance: 0.45,
                new[]
                {
                    new RivalOwnFlight(1, "its own satellites to low orbit", "leo", 0.12, false),
                    new RivalOwnFlight(3, "a government cargo to polar orbit", "polar", 0.12, false),
                    new RivalOwnFlight(6, "the first flight of its new " + names.RivalRocket + " upper stage, to high orbit", "high", 0.35, true),
                    new RivalOwnFlight(8, "its own satellites to low orbit", "leo", 0.12, false),
                },
                quotes, priceMPerKg: 4.2 * PerTonne);

            var bands = new[]
            {
                new CoverageBand("trop", "Tropics (0 to 23°)", 0, 23, 0.60, "Many people, fewer paying customers."),
                new CoverageBand("mid", "Mid-latitudes (23 to 50°)", 23, 50, 1.30, "Most of your paying customers: cities, farms, shipping lanes."),
                new CoverageBand("high", "High latitudes (50 to 66°)", 50, 66, 0.50, "Northern Europe, Canada, fisheries."),
                new CoverageBand("polar", "Polar (66 to 90°)", 66, 90, 0.35, "Arctic shipping, research stations, oil fields. Few, but they pay well."),
            };
            var shells = new[]
            {
                new ShellDefinition("mid", "Mid-latitude shell", 53, 550, "leo", new[] { 0.07, 0.10, 0.08, 0.0 },
                    "Tilted 53° to the equator, 550 km up. Most time over the mid-latitudes, where most customers are. Never covers the poles."),
                new ShellDefinition("low", "Low shell at 35°", 35, 500, "leo", new[] { 0.11, 0.085, 0.0, 0.0 },
                    "Tilted 35°, your site's own latitude, the cheapest to reach. Dense over the tropics. Nothing above 40°."),
                new ShellDefinition("polar", "Polar shell", 97, 600, "polar", new[] { 0.035, 0.045, 0.06, 0.12 },
                    "Over the poles, 600 km up. Covers the whole Earth thinly, the poles well. Costs polar-orbit payload to deploy."),
            };
            var constellation = new ConstellationDefinition(
                new ConstellationTunables(satelliteMassKg: 80, satelliteCostM: 0.30, setupCostM: 2, minimumForService: 4, maximumTarget: 30), bands, shells);

            var markets = new[] { new MarketDefinition("leo", 5.5 * PerTonne, 4000), new MarketDefinition("polar", 7.0 * PerTonne, 2500) };

            var wren = new StartingDesign("Wren", new DesignSheet(new StageDesign("torch", 5, 7), new StageDesign("torch", 1, 6), "std"), new[] { "leo" }, 4, null);

            var openings = opening == null ? new OpeningFlightDefinition[0] : new[] { opening };
            return new ScenarioDefinition(id, names, tunables, destinations, engines, fairings, jobs, rivalDef, constellation, markets, wren, openings);
        }

        static string LastWord(string text)
        {
            var i = text.LastIndexOf(' ');
            return i < 0 ? text : text.Substring(i + 1);
        }
    }
}
