using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Flight.StandIn;
using Spatium.Company.Random;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Tests.EditMode.Company.Support.RealNumbers;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>The three implementations behind the flight contract that a rig is wired with.</summary>
    public sealed class FlightSide
    {
        public FlightSide(IFlightProof proof, IFlightResolver resolver, IDesignCostInputs costInputs)
        {
            Proof = proof;
            Resolver = resolver;
            CostInputs = costInputs;
        }

        public IFlightProof Proof { get; }
        public IFlightResolver Resolver { get; }
        public IDesignCostInputs CostInputs { get; }

        /// <summary>The paper game's rocket equation (<c>Flight/StandIn/Paper*</c>); <paramref name="resolver"/> replaces its resolver when given.</summary>
        public static FlightSide Paper(IKeyedRandom random, IFlightResolver resolver)
        {
            var paper = new PaperRocketData().Load();
            var model = new PaperRocketModel(paper);
            var proof = new PaperFlightProof(model, paper, random);
            return new FlightSide(proof, resolver ?? new PaperFlightResolver(model, proof, random), new PaperDesignCostInputs(paper));
        }

        /// <summary>
        /// The simulation's recorded numbers (<c>Support/RealNumbers</c>), calibrated on the scenario's starting rocket;
        /// <paramref name="resolver"/> replaces its resolver when given.
        /// </summary>
        public static FlightSide Recorded(ScenarioDefinition scenario, IKeyedRandom random, IFlightResolver resolver)
        {
            var recorded = new RecordedRocketData().Load();
            var model = new RecordedRocketModel(recorded, scenario.StartingDesign);
            var variation = new TriangularVariation(recorded);
            return new FlightSide(new RecordedFlightProof(model, recorded, variation, random), resolver ?? new RecordedFlightResolver(model, variation, random),
                new RecordedDesignCostInputs(recorded));
        }
    }

    /// <summary>
    /// The tests' composition root for the company game: the whole graph wired by hand with a stand-in behind the flight contract —
    /// the paper game's (<see cref="Paper"/>, <see cref="YearOne"/>) or the simulation's recorded numbers (<see cref="Real"/>).
    /// Sprint 8 registers the same graph in a VContainer installer; nothing here is a service locator.
    /// </summary>
    public sealed class CompanyRig
    {
        public CompanyRig(IScenarioSource scenarioSource) : this(scenarioSource, null)
        {
        }

        /// <summary>With <paramref name="resolver"/> standing in for the paper resolver (a test's scripted outcomes); null = the paper one.</summary>
        public CompanyRig(IScenarioSource scenarioSource, IFlightResolver resolver) : this(scenarioSource.Load(), new KeyedRandom(),
            (scenario, random) => FlightSide.Paper(random, resolver))
        {
        }

        CompanyRig(ScenarioDefinition scenario, IKeyedRandom keyedRandom, System.Func<ScenarioDefinition, IKeyedRandom, FlightSide> flightSide)
        {
            Scenario = scenario;
            var s = Scenario;
            Random = keyedRandom;
            var flight = flightSide(s, Random);
            Proof = flight.Proof;
            Resolver = flight.Resolver;
            CostInputs = flight.CostInputs;

            Calendar = new CompanyCalendar(s);
            var ledger = new Ledger();
            var news = new NewsWire(Random);
            var events = new CompanyEvents(Calendar, new CompanyEventTable());
            Mapper = new SheetMapper();
            Engines = new EngineLines(s, ledger, news, events, Calendar);
            Cost = new FlightCostModel(s, CostInputs, Engines, Mapper, Proof);
            Reliability = new Reliability(s, CostInputs, Mapper);
            var heritage = new Heritage();
            Office = new DesignOffice(s, Engines, ledger, events);
            Planner = new FlightPlanner(s, Proof, Mapper, Cost, Reliability, Engines, Calendar);
            var records = new FlightRecords(s, Cost, events);
            Rival = new RivalScript(s, Random, news, events, records, Calendar);
            Questions = new QuestionDesk(s, ledger, news, Rival, events, Calendar);
            var outcome = new FlightOutcome(s, ledger, news, heritage, records, Questions, Calendar);
            Flights = new FlightOperations(Planner, Resolver, Random, Mapper, outcome, Reliability);
            Manifest = new Manifest(s, Proof, Mapper, Engines);
            var dispatcher = new ManifestDispatcher(Manifest, Planner, Flights);
            Factory = new Factory(s, ledger);
            Constellation = new ConstellationRules(s, ledger);
            var market = new JobMarket(s, ledger, Rival, news, events, Questions, Calendar);
            var finance = new CompanyFinance(s, ledger, Engines, Constellation);
            Fit = new FitRules(s, Proof, Mapper);
            var lookahead = new Lookahead(s, Planner, Manifest, Fit, events, finance, Calendar);
            var monthStart = new MonthStart(s, market, news, events, Manifest, lookahead, Calendar);
            var monthEnd = new MonthEnd(dispatcher, Rival, market, finance, Factory, monthStart);
            Chief = new ChiefEngineer(s, Proof, Mapper, Cost, Office, Reliability, Engines);
            var rules = new CompanyRules(new JobDesk(s, Manifest), new Engineering(Office, Engines), new Operations(Manifest, dispatcher, Factory, Constellation),
                monthEnd, Questions);
            Walker = new CompanyStateWalker();
            Processor = new CompanyCommandProcessor(rules, Walker, Calendar);
            NewGame = new NewGame(s, Cost, news, Flights, lookahead);
            var session = new CompanySession(NewGame, Processor);
            Session = session;
            Source = session;

            Overview = new CompanyOverviewReader(s, session, Calendar, Constellation, finance);
            FactoryAndPad = new FactoryAndPadReader(s, session, Factory, Calendar);
            Jobs = new JobsBoardReader(s, session, Calendar, Fit);
            ManifestRows = new ManifestReader(session, Manifest, Planner, Factory, Calendar);
            var facts = new DesignFacts(Office, Engines, Reliability, Cost, Proof, Mapper, new StageReader(s, CostInputs, Mapper));
            Desk = new DesignDeskReader(s, session, facts, new PerformanceReader(s, Proof, Mapper, Cost, Calendar), Chief, Fit);
            EngineLines = new EngineLinesReader(s, session, Engines, Calendar);
            Events = new EventsReader(s, session, Calendar, Questions, Walker);
            Network = new NetworkReader(s, session, Constellation, Cost, Proof, Mapper);
            RivalView = new RivalReader(s, session, Calendar);
            Record = new RecordReader(s, session, Walker, Cost, Engines, Constellation);
            Timeline = new TimelineReader(s, session, Calendar, ManifestRows, RivalView, FactoryAndPad);
        }

        public ScenarioDefinition Scenario { get; }
        public IKeyedRandom Random { get; }
        public IFlightProof Proof { get; }
        public IFlightResolver Resolver { get; }
        public IDesignCostInputs CostInputs { get; }
        public ICompanyCalendar Calendar { get; }
        public ISheetMapper Mapper { get; }
        public IEngineLines Engines { get; }
        public IFlightCostModel Cost { get; }
        public IReliability Reliability { get; }
        public IDesignOffice Office { get; }
        public IFlightPlanner Planner { get; }
        public IRivalScript Rival { get; }
        public IQuestionDesk Questions { get; }
        public IFlightOperations Flights { get; }
        public IManifest Manifest { get; }
        public IFactory Factory { get; }
        public IConstellationRules Constellation { get; }
        public IFitRules Fit { get; }
        public IChiefEngineer Chief { get; }
        public CompanyStateWalker Walker { get; }
        public ICompanyCommandProcessor Processor { get; }
        public INewGame NewGame { get; }
        public ICompanySession Session { get; }
        public ICompanyStateSource Source { get; }

        public ICompanyOverviewReader Overview { get; }
        public IFactoryAndPadReader FactoryAndPad { get; }
        public IJobsBoardReader Jobs { get; }
        public IManifestReader ManifestRows { get; }
        public IDesignDeskReader Desk { get; }
        public IEngineLinesReader EngineLines { get; }
        public IEventsReader Events { get; }
        public INetworkReader Network { get; }
        public IRivalReader RivalView { get; }
        public IRecordReader Record { get; }
        public ITimelineReader Timeline { get; }

        public CompanyState State => Source.Current;

        public static CompanyRig Paper() => new CompanyRig(new PaperYearOneScenario());
        public static CompanyRig YearOne() => new CompanyRig(new YearOneScenario());

        /// <summary>The real-numbers year on the recorded stand-in.</summary>
        public static CompanyRig Real() => Real(null);

        /// <summary>The real-numbers year with <paramref name="resolver"/> deciding its flights (a test's scripted outcomes); null = the recorded stand-in's.</summary>
        public static CompanyRig Real(IFlightResolver resolver) => new CompanyRig(new RealYearOneScenario().Load(), new KeyedRandom(),
            (scenario, random) => FlightSide.Recorded(scenario, random, resolver));

        public CompanyState Start(string seed)
        {
            Session.Start(seed, new CompanyIdentity());
            return State;
        }

        public CommandResult Do(ICompanyCommand command) => Session.Apply(command);
    }
}
