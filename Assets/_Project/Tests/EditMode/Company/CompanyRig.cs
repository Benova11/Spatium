using System;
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

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The tests' composition root for the company game: the whole graph wired by hand with the paper stand-in behind the flight
    /// contracts (the estimator, the proof source, the resolver). Sprint 8 registers the same graph in a VContainer installer; nothing here is a service locator.
    /// </summary>
    public sealed class CompanyRig
    {
        public CompanyRig(IScenarioSource scenarioSource) : this(scenarioSource, null)
        {
        }

        /// <summary>With <paramref name="resolver"/> standing in for the paper resolver (a test's scripted outcomes); null = the paper one.</summary>
        public CompanyRig(IScenarioSource scenarioSource, IFlightResolver resolver) : this(scenarioSource, resolver, null)
        {
        }

        /// <summary>With <paramref name="estimator"/> wrapping the paper estimator (a test's flight side with other data); null = the paper one.</summary>
        public CompanyRig(IScenarioSource scenarioSource, IFlightResolver resolver, Func<IFlightEstimator, IFlightEstimator> estimator)
        {
            Scenario = scenarioSource.Load();
            var s = Scenario;
            Random = new KeyedRandom();
            var paper = new PaperRocketData().Load();
            var model = new PaperRocketModel(paper);
            var paperEstimator = new PaperFlightEstimator(model, paper, Random);
            Estimator = estimator != null ? estimator(paperEstimator) : paperEstimator;
            Resolver = resolver ?? new PaperFlightResolver(model, Estimator, Random);
            ProofSource = new EstimateProofSource(Estimator);
            CostInputs = new PaperDesignCostInputs(paper);

            Calendar = new CompanyCalendar(s);
            var ledger = new Ledger();
            var news = new NewsWire(Random);
            var events = new CompanyEvents(Calendar, new CompanyEventTable());
            Mapper = new SheetMapper();
            Fingerprint = new ProofFingerprint(Estimator);
            Performance = new DesignPerformance(Estimator, Fingerprint, Mapper);
            var proofs = new ProofDesk(s, Estimator, Fingerprint, Mapper);
            ProofQueue = proofs;
            Engines = new EngineLines(s, ledger, news, events, Calendar);
            Cost = new FlightCostModel(s, CostInputs, Engines, Mapper, Performance);
            Reliability = new Reliability(s, CostInputs, Mapper);
            var heritage = new Heritage();
            Office = new DesignOffice(s, Engines, ledger, events, proofs);
            Planner = new FlightPlanner(s, Performance, Mapper, Cost, Reliability, Engines, Calendar);
            var records = new FlightRecords(s, Cost, events);
            Rival = new RivalScript(s, Random, news, events, records, Calendar);
            Questions = new QuestionDesk(s, ledger, news, Rival, events, Calendar);
            var outcome = new FlightOutcome(s, ledger, news, heritage, records, Questions, Calendar);
            Flights = new FlightOperations(Planner, Resolver, Random, Mapper, outcome, Reliability, new RouteBook(Performance));
            Manifest = new Manifest(s, Performance, Mapper, Engines);
            var dispatcher = new ManifestDispatcher(Manifest, Planner, Flights);
            Factory = new Factory(s, ledger);
            Constellation = new ConstellationRules(s, ledger);
            var market = new JobMarket(s, ledger, Rival, news, events, Questions, Calendar);
            var finance = new CompanyFinance(s, ledger, Engines, Constellation);
            Fit = new FitRules(s, Performance, Mapper);
            var lookahead = new Lookahead(s, Planner, Manifest, Fit, events, finance, Calendar);
            var monthStart = new MonthStart(s, market, news, events, Manifest, lookahead, Calendar);
            var monthEnd = new MonthEnd(dispatcher, Rival, market, finance, Factory, monthStart);
            Chief = new ChiefEngineer(s, Performance, Mapper, Cost, Office, Reliability, Engines);
            var rules = new CompanyRules(new JobDesk(s, Manifest), new Engineering(Office, Engines, proofs), new Operations(Manifest, dispatcher, Factory, Constellation),
                monthEnd, Questions);
            Walker = new CompanyStateWalker();
            Processor = new CompanyCommandProcessor(rules, Walker, Calendar);
            NewGame = new NewGame(s, Cost, news, Flights, lookahead, proofs);
            var session = new CompanySession(NewGame, Processor);
            Session = session;
            Source = session;

            Overview = new CompanyOverviewReader(s, session, Calendar, Constellation, finance);
            FactoryAndPad = new FactoryAndPadReader(s, session, Factory, Calendar);
            Jobs = new JobsBoardReader(s, session, Calendar, Fit);
            ManifestRows = new ManifestReader(session, Manifest, Planner, Factory, Calendar);
            var facts = new DesignFacts(Office, Engines, Reliability, Cost, Performance, Mapper, new StageReader(s, CostInputs, Mapper));
            Desk = new DesignDeskReader(s, session, facts, new PerformanceReader(s, Performance, Mapper, Cost, Calendar), Chief, Fit);
            EngineLines = new EngineLinesReader(s, session, Engines, Calendar);
            Events = new EventsReader(s, session, Calendar, Questions, Walker);
            Network = new NetworkReader(s, session, Constellation, Cost, Performance, Mapper);
            RivalView = new RivalReader(s, session, Calendar);
            Record = new RecordReader(s, session, Walker, Cost, Engines, Constellation);
            Timeline = new TimelineReader(s, session, Calendar, ManifestRows, RivalView, FactoryAndPad);
        }

        public ScenarioDefinition Scenario { get; }
        public IKeyedRandom Random { get; }
        public IFlightEstimator Estimator { get; }
        public IProofSource ProofSource { get; }
        public IProofFingerprint Fingerprint { get; }
        public IDesignPerformance Performance { get; }
        public IProofQueue ProofQueue { get; }

        /// <summary>
        /// True (the default): the rig plays the proof service — after the start and after every accepted command it proves what is pending
        /// with <see cref="ProofSource"/> and applies the <c>AcceptProof</c> commands. False: proofs stay provisional until a test accepts them.
        /// </summary>
        public bool ProvesAtOnce { get; set; } = true;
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

        public CompanyState Start(string seed)
        {
            Session.Start(seed, new CompanyIdentity());
            if (ProvesAtOnce)
                AcceptPendingProofs();
            return State;
        }

        public CommandResult Do(ICompanyCommand command)
        {
            var result = Session.Apply(command);
            if (result.Accepted && ProvesAtOnce)
                AcceptPendingProofs();
            return result;
        }

        /// <summary>What the proof service does, at once: every pending ticket proven by <see cref="ProofSource"/> and accepted by command.</summary>
        public void AcceptPendingProofs()
        {
            foreach (var ticket in ProofQueue.Pending(State))
                Session.Apply(new AcceptProof(ProofSource.Prove(ticket.Sheet, ticket.DestinationId, ticket.Fingerprint)));
        }
    }
}
