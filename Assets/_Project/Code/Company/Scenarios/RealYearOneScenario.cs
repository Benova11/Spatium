using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Scenarios
{
    /// <summary>
    /// Year one on the simulation's numbers (S8 T2): the paper year's shape — three opening jobs that conflict, a rival that bids and
    /// fails, one engine or two — on a rocket the parts catalogue builds and the flight simulation has flown. Beside the paper port
    /// (<see cref="PaperYearOneScenario"/>), which stays the paper game exactly.
    /// <para><b>The rocket.</b> Wren is LV-1's class from the 3.7 m parts: nine Torch engines under 38 m of tank, one Torch under the
    /// 6 m upper stage — 400 t at lift-off. One engine type on both stages: cheap units, one point of failure.</para>
    /// <para><b>The sheet, in parts terms</b> (the flight side maps these; the recorded table is made by
    /// <c>Tests/EditMode/Sim/YearOne/YearOneRocketNumbersTests</c>): booster tank steps 1–5 are 32, 38, 48, 54 and 64 m of 3.7 m tank
    /// (the lengths the 16 m and 6 m sections make); the nine-engine thrust structure flies 8 or 9 engines; upper tank steps 1–2 are 6 m
    /// (the engine tank alone) and 12 m, one engine. <b>Torch</b> is <c>engine_booster</c> as the catalogue has it (850 kN, 327/300 s).
    /// <b>Vela</b> is <c>engine_vacuum</c> as the catalogue has it (930 kN, 363 s; upper stage only). <b>Halcyon</b> is a stated variant
    /// of <c>engine_booster</c> the catalogue does not have yet: 980 kN, 347/318 s, 540 kg (staged combustion: +6 % specific impulse,
    /// +15 % thrust, +70 kg). One nose cover, <c>fairing_3m7</c>.</para>
    /// <para><b>Money</b> is the paper game's times <see cref="MoneyScale"/>; payload masses are the simulation's, about
    /// <see cref="MassScale"/> times the paper's (11.44 t against 1.52 t to low orbit). Every number of the year is in one of the tables
    /// below, once.</para>
    /// </summary>
    public sealed class RealYearOneScenario : IScenarioSource
    {
        /// <summary>Money against the paper game: a 400 t rocket costs about 43 M a flight where the paper Wren costs 7 M.</summary>
        const double MoneyScale = 6.0;

        /// <summary>Payload against the paper game, kg per paper kg (11 440 / 1 520, rounded): scales market demand and satellite mass.</summary>
        const double MassScale = 7.5;

        const double PerTonne = 1.0 / 1000.0;

        static double M(double paperM) => paperM * MoneyScale;

        public ScenarioDefinition Load()
        {
            var names = new ScenarioNames("Saltmarsh Launch", "Sable Point", launchSiteLatitudeDeg: 28.5, "Ines Varga", "Kestrel Orbital", "Kestrel", "Mara Ilves",
                "Talon", 2031);
            return new ScenarioDefinition("year-one-real", names, Tunables(), Destinations(), Engines(), Fairings(), Jobs(names), Rival(names), Constellation(),
                Markets(), Wren(), new[] { Opening() });
        }

        // ---- The rocket ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Wren Block 1 and what the simulation says it carries. Proven by flying (Core <c>FlightProof</c>, full trim, 200 km circular from
        /// 28.5° N, 2026-11-29, <c>YearOneRocketNumbersTests</c>): 11.44 t due east, 8.58 t to a polar orbit (the hall estimate says 11.77 t
        /// and 9.28 t). High orbit is not flown yet: 1.6 t is what the low-orbit flight has left for the 2 457 m/s transfer burn.
        /// </summary>
        static StartingDesign Wren() => new StartingDesign("Wren", new DesignSheet(new StageDesign("torch", 9, 2), new StageDesign("torch", 1, 1), "std"),
            new[] { "leo" }, flightsBefore: 4,
            new[]
            {
                new ReferencePayload("leo", 11440, "proven by flying, 200 km due east from 28.5° N (Core FlightProof, 2026-11-29)"),
                new ReferencePayload("polar", 8580, "proven by flying, 200 km at 90° from 28.5° N (Core FlightProof, 2026-11-29)"),
            });

        static IReadOnlyList<DestinationDefinition> Destinations() => new[]
        {
            new DestinationDefinition("leo", "Low orbit", "A circular orbit 200 km up, flown due east from Sable Point to borrow the Earth's spin.", "easy", 0, "polar"),
            new DestinationDefinition("polar", "Polar orbit",
                "An orbit over both poles, 200 km up. From 28.5° north the rocket cannot borrow the Earth's spin: the same Wren carries a quarter less.",
                "costly from your site", 0, "high"),
            new DestinationDefinition("high", "High orbit",
                "A transfer orbit that climbs to 36 000 km, where communications satellites live: 2.5 km/s more than low orbit.", "a long climb", 0, "high"),
        };

        static IReadOnlyList<EngineDefinition> Engines() => new[]
        {
            // 40 built: four Wrens of ten engines before the year.
            new EngineDefinition("torch", "Torch", "gas-generator methane engine (engine_booster)", upperStageOnly: false, firstUnitCostM: M(1.00),
                routineFailureChance: 0.003, unitsBuiltAtStart: 40, qualifiedAtStart: true, qualificationCostM: 0, qualificationMonths: 0, firstFlightFailureChance: 0,
                firstFlightCause: "",
                routineCauses: new[] { "a turbopump bearing wore through", "a gas-generator valve stuck half open", "an igniter cable chafed through" },
                blurb: "Your workhorse on both stages. Simple and cheap, 40 built so far. The least efficient of the three."),
            new EngineDefinition("hal", "Halcyon", "staged-combustion methane engine (a variant of engine_booster)", false, M(1.30), 0.005, 0, false, M(7), 3, 0.08,
                "a turbopump seal leaked and the engine shut itself down",
                new[] { "a preburner ran hot and the engine shut down", "a turbopump seal leaked" },
                "About 6 % more push per kilogram of fuel and 15 % more thrust: the long tanks pay off. New: 42 M and 3 months to qualify."),
            new EngineDefinition("vela", "Vela", "vacuum upper-stage methane engine (engine_vacuum)", true, M(1.20), 0.004, 0, false, M(7), 3, 0.06,
                "it failed to ignite in vacuum",
                new[] { "the nozzle extension cracked", "an ignition valve failed to open" },
                "A large-nozzle engine for the upper stage only: about a fifth more payload. A second engine line: 42 M and 3 months to qualify."),
        };

        static IReadOnlyList<FairingDefinition> Fairings() => new[]
        {
            new FairingDefinition("std", "Standard", M(0.30), 0, flownAtStart: true, "Standard nose cover, 3.7 m (fairing_3m7)."),
        };

        // ---- The company's tunables -------------------------------------------------------------------------------------------------

        static CompanyTunables Tunables()
        {
            // The refit a change needs: shown in weeks, applied in whole months (four weeks to the month).
            const int tankRefitMonths = 1, countRefitMonths = 1, engineRefitMonths = 2, weeksPerMonth = 4;
            return new CompanyTunables(
                // Cash for two failures: 120 M against a 43 M rocket and 12 M a month of fixed costs; the bank stops at 60 M of overdraft.
                // Overtime and the second shift are priced so an extra rocket costs about 60 M: worth it for a big job, not for a small one.
                new EconomyTunables(startCashM: M(20), monthlyFixedM: M(2), overdraftFloorM: M(-10), monthlyInterest: 0.03, fixedPerFlightM: M(1.0),
                    learningRate: 0.85, tankCostMPerKgByStage: new[] { 0.025 * PerTonne, 0.06 * PerTonne }),
                new FactoryTunables(rocketsPerMonth: 0.5, startProgress: 0.2, startReady: 1, overtimeCostM: M(3), overtimeBoost: 0.3,
                    secondShiftCostMPerMonth: M(2), secondShiftBoost: 0.2),
                new PadTunables(slotsPerMonth: 2, firstFlightSlots: 2, routeFlightSlots: 1, daysPerSlot: 14),
                new DesignTunables(boosterMaxTankSteps: 5, upperMaxTankSteps: 2, boosterMaxEngines: 9, upperMaxEngines: 1, blockBaseM: M(1.2),
                    blockPerFieldM: M(0.6), engineSwapM: M(2.0), variantToolingM: M(1.5), maxDesigns: 3,
                    refitWeeks: tankRefitMonths * weeksPerMonth, refitWeeksNewCount: countRefitMonths * weeksPerMonth, refitWeeksNewEngine: engineRefitMonths * weeksPerMonth,
                    refitMonths: tankRefitMonths, refitMonthsNewCount: countRefitMonths, refitMonthsNewEngine: engineRefitMonths),
                new ReliabilityTunables(structureFailureChance: 0.004, boosterStretch: 0.02, upperStretch: 0.02, boosterNewCluster: 0.025,
                    upperNewArrangement: 0.02, groundingMonths: 1),
                new JobTunables(reflightPayFraction: 0.75, reflightExtraMonths: 2, missPenaltyFraction: 0.2, expediteCostM: M(2), undercutFraction: 0.2,
                    undercutMonth: 4, breakFeeM: M(1.0)),
                // The paper's search, its money weights divided by the money scale so risk and margin weigh as they did.
                new ChiefEngineerTunables(boosterMinTankSteps: 1, candidateMinMarginMs: 40, cheapMinMarginMs: 60, reliableMinMarginMs: 150,
                    cheapChangeDivisor: 3, reliableRiskWeight: 100, reliableChangeWeight: 0.2 / MoneyScale, reliableFlightCostWeight: 0.05 / MoneyScale,
                    reliableMarginCapMs: 300, reliableMarginDivisor: 100, capableCostFactor: 1.6, capableCostAddM: M(4), capableMeasure: CapableMeasure.Payload),
                new FitTunables(safeMarginMs: 110));
        }

        // ---- Jobs -------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The opening three conflict as in the paper year, sized on Wren's proven payloads: Lattice is easy and pays little (7 t of
        /// 11.4 t); Meridian is the polar job the site makes expensive (8.4 t of 8.58 t: marginal); Halo is just beyond the rocket as
        /// built (2.9 t to high orbit against 1.6 t, and against 2.8 t with the longest tanks: it takes a better upper-stage engine). Two more
        /// jobs than the paper year (Tern-2, Kite) keep more work on the table than the factory has rockets, so the rival takes its share.
        /// The year's prize is <see cref="PrizeJob"/>.
        /// </summary>
        static IReadOnlyList<JobDefinition> Jobs(ScenarioNames names) => new[]
        {
            new JobDefinition("lattice1", "Lattice swarm", "Lattice Networks", "12 data satellites", "leo", 7000, "std", M(10), appearMonth: 0, deadlineMonth: 1,
                rivalBidMonth: 0, false, -1, "", false, "Easy. Your rocket does this today with room to spare. Pays little."),
            new JobDefinition("meridian", "Meridian imaging satellite", "Meridian Earthwatch", "one Earth-imaging satellite", "polar", 8400, "std", M(18), 0, 3, 1,
                false, -1, "", false, "Polar orbit. Your site's latitude makes this expensive: your rocket only just reaches it with this load."),
            new JobDefinition("halo", "Halo-7 comsat", "Halo Telecom", "a communications satellite", "high", 2900, "std", M(26), 0, 6, 2, false, -1, "", false,
                "High orbit. Beyond your rocket as built, and beyond longer tanks alone: it needs a better upper-stage engine, and that takes months."),
            new JobDefinition("ride", "Polar rideshare", "four university and start-up teams", "four small satellites", "polar", 3000, "std", M(7), 3, 8, 5, false, -1,
                "", true, "Small, and it can share a flight with another polar payload if the rocket has room."),
            new JobDefinition("tern", "Tern-2 radar satellite", "Tern Maritime", "a radar satellite for ship tracking", "polar", 7500, "std", M(13), 3, 6, 4, false,
                -1, "", false, "Polar again, a little lighter than Meridian. Your rocket carries it; so does " + names.RivalShortName + "'s."),
            new JobDefinition("weather", "Weather satellite", "the national weather service", "a polar weather satellite", "polar", 10500, "std", M(22), 4, 9, 6,
                false, -1, "", false, "Heavier than anything you have put in polar orbit — and heavier than " + names.RivalShortName + " can lift there."),
            new JobDefinition("lattice2", "Lattice swarm, batch 2", "Lattice Networks", "15 data satellites", "leo", 9000, "std", M(12), 5, 8, 7, false, -1,
                "lattice1", false, "A repeat customer. They go back to whoever flew batch 1."),
            new JobDefinition("kite", "Kite cargo", "Kite Orbital Services", "propellant and spares for a servicing tug", "leo", 10500, "std", M(11), 6, 10, 7,
                false, -1, "", false, "Nearly a full load to low orbit, late in the year, when the rockets are spoken for."),
            PrizeJob(names),
        };

        /// <summary>
        /// The late-year prize (in place of the paper's Moon probe, which is out of scope): a named, deadline-bound first with the rival
        /// racing for it. 3.6 t to high orbit is beyond a Wren that was only stretched (2.7 t) or only given a Vela (3.2 t): it rewards
        /// having done both, or having opened the Halcyon line, by the autumn. No contract: the first to fly it wins.
        /// </summary>
        static JobDefinition PrizeJob(ScenarioNames names) => new JobDefinition("anchor", "Aurora anchor satellite", "the Aurora broadcasting union (open competition)",
            "a heavy broadcast satellite", "high", 3600, "std", M(16), appearMonth: 6, deadlineMonth: 11, rivalBidMonth: -1, isPrize: true, rivalAttemptMonth: 10, "",
            false, "An open competition: the first company to put Aurora's 3.6 t anchor satellite in high orbit wins the contract. No signing: the first to fly it " +
                   "wins. " + names.RivalShortName + " has announced an attempt in November.");

        // ---- The rival --------------------------------------------------------------------------------------------------------------

        static RivalDefinition Rival(ScenarioNames names)
        {
            var rival = names.RivalShortName;
            var surname = LastWord(names.RivalFounder);
            var quotes = new RivalQuotes(
                names.RivalFounder + ", " + rival + " founder: \"Three good jobs on the table. We will take whatever is left.\"",
                new[] { surname + ": \"Thank you for leaving it for us.\"", surname + ": \"We were hoping nobody would bid.\"", surname + ": \"Another one for the " + names.RivalRocket + ".\"" },
                surname + ": \"We will find it, fix it and fly.\"",
                surname + ": \"Launch should not cost what it costs. We are proving it.\"");
            // Talon carries a little more than Wren Block 1 to low orbit and to polar orbit, and nothing to high orbit before its new
            // upper stage flies. It bids only for what it can carry: the weather satellite is beyond it.
            return new RivalDefinition(
                new[] { new RivalReach("leo", 14000, false), new RivalReach("polar", 9500, false), new RivalReach("high", 5000, true) },
                newUpperStageMonth: 7, upperStageRetryMonths: 3, failureChance: 0.12, prizeAttemptFailureChance: 0.45,
                new[]
                {
                    new RivalOwnFlight(1, "its own satellites to low orbit", "leo", 0.12, false),
                    new RivalOwnFlight(3, "a government cargo to polar orbit", "polar", 0.12, false),
                    new RivalOwnFlight(6, "the first flight of its new " + names.RivalRocket + " upper stage, to high orbit", "high", 0.35, true),
                    new RivalOwnFlight(8, "its own satellites to low orbit", "leo", 0.12, false),
                },
                quotes, priceMPerKg: M(4.2) / MassScale * PerTonne);
        }

        // ---- The constellation, the market, the opening flight -------------------------------------------------------------------------

        /// <summary>The Relay satellite, kg: the paper's 80 kg at the mass scale.</summary>
        const double RelayMassKg = 80 * MassScale;

        static ConstellationDefinition Constellation()
        {
            var bands = new[]
            {
                new CoverageBand("trop", "Tropics (0 to 23°)", 0, 23, M(0.60), "Many people, fewer paying customers."),
                new CoverageBand("mid", "Mid-latitudes (23 to 50°)", 23, 50, M(1.30), "Most of your paying customers: cities, farms, shipping lanes."),
                new CoverageBand("high", "High latitudes (50 to 66°)", 50, 66, M(0.50), "Northern Europe, Canada, fisheries."),
                new CoverageBand("polar", "Polar (66 to 90°)", 66, 90, M(0.35), "Arctic shipping, research stations, oil fields. Few, but they pay well."),
            };
            var shells = new[]
            {
                new ShellDefinition("mid", "Mid-latitude shell", 53, 550, "leo", new[] { 0.07, 0.10, 0.08, 0.0 },
                    "Tilted 53° to the equator, 550 km up. Most time over the mid-latitudes, where most customers are. Never covers the poles."),
                new ShellDefinition("low", "Low shell at 28.5°", 28.5, 500, "leo", new[] { 0.11, 0.085, 0.0, 0.0 },
                    "Tilted 28.5°, your site's own latitude, the cheapest to reach. Dense over the tropics. Nothing above 35°."),
                new ShellDefinition("polar", "Polar shell", 97, 600, "polar", new[] { 0.035, 0.045, 0.06, 0.12 },
                    "Over the poles, 600 km up. Covers the whole Earth thinly, the poles well. Costs polar-orbit payload to deploy."),
            };
            return new ConstellationDefinition(
                new ConstellationTunables(satelliteMassKg: RelayMassKg, satelliteCostM: M(0.30), setupCostM: M(2), minimumForService: 4, maximumTarget: 30), bands, shells);
        }

        /// <summary>Market cargo: the paper's prices per paper tonne and demand, at the money and mass scales.</summary>
        static IReadOnlyList<MarketDefinition> Markets() => new[]
        {
            new MarketDefinition("leo", M(5.5) / MassScale * PerTonne, 4000 * MassScale),
            new MarketDefinition("polar", M(7.0) / MassScale * PerTonne, 2500 * MassScale),
        };

        static OpeningFlightDefinition Opening() => new OpeningFlightDefinition("relay-1", "Relay-1", "leo", "mid", RelayMassKg, M(0.6), "opening-relay-1",
            "Your own relay satellite, a lone demonstrator on a trial contract.");

        static string LastWord(string text)
        {
            var i = text.LastIndexOf(' ');
            return i < 0 ? text : text.Substring(i + 1);
        }
    }
}
