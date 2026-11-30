using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Random;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.Session;
using Spatium.Company.State;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The company game's own graph (S8 T3; ADR-0025): the scenario, the rules, the command processor, the session and the read models
    /// — what the tests' <c>CompanyRig</c> wires by hand, registered once. Each class answers to the contracts it implements; the flight
    /// contracts it asks for (<c>IFlightEstimator</c>, <c>IFlightResolver</c>, <c>IDesignCostInputs</c>) come from
    /// <see cref="CompanyFlightInstaller"/>. The scenario stays the code table behind <see cref="IScenarioSource"/> for now.
    /// </summary>
    static class CompanyRulesInstaller
    {
        public static void Register(IContainerBuilder builder)
        {
            builder.Register<RealYearOneScenario>(Lifetime.Scoped).As<IScenarioSource>();
            builder.Register<ScenarioDefinition>(resolver => resolver.Resolve<IScenarioSource>().Load(), Lifetime.Scoped);
            builder.Register<KeyedRandom>(Lifetime.Scoped).As<IKeyedRandom>();

            // Rules.
            Rule<CompanyCalendar>(builder);
            Rule<Ledger>(builder);
            Rule<NewsWire>(builder);
            Rule<CompanyEventTable>(builder);
            Rule<CompanyEvents>(builder);
            Rule<SheetMapper>(builder);
            Rule<ProofFingerprint>(builder);
            Rule<DesignPerformance>(builder);
            Rule<ProofDesk>(builder);
            Rule<EngineLines>(builder);
            Rule<FlightCostModel>(builder);
            Rule<Reliability>(builder);
            Rule<Heritage>(builder);
            Rule<DesignOffice>(builder);
            Rule<FlightPlanner>(builder);
            Rule<FlightRecords>(builder);
            Rule<RivalScript>(builder);
            Rule<QuestionDesk>(builder);
            Rule<FlightOutcome>(builder);
            Rule<RouteBook>(builder);
            Rule<FlightOperations>(builder);
            Rule<Manifest>(builder);
            Rule<ManifestDispatcher>(builder);
            Rule<Factory>(builder);
            Rule<ConstellationRules>(builder);
            Rule<JobMarket>(builder);
            Rule<CompanyFinance>(builder);
            Rule<FitRules>(builder);
            Rule<Lookahead>(builder);
            Rule<MonthStart>(builder);
            Rule<MonthEnd>(builder);
            Rule<ChiefEngineer>(builder);
            Rule<JobDesk>(builder);
            Rule<Engineering>(builder);
            Rule<Operations>(builder);
            Rule<CompanyRules>(builder);
            Rule<NewGame>(builder);

            // State, commands, session. Writers take the tracked session (CompanySessionInstaller); the read models take the state source.
            builder.Register<CompanyStateWalker>(Lifetime.Scoped).As<ICompanyStateCopier, ICompanyStateHasher>();
            builder.Register<CompanyCommandProcessor>(Lifetime.Scoped).As<ICompanyCommandProcessor>();
            builder.Register<CompanySession>(Lifetime.Scoped).AsSelf().As<ICompanyStateSource>();

            // Read models (UX year-one §14).
            Rule<CompanyOverviewReader>(builder);
            Rule<FactoryAndPadReader>(builder);
            Rule<JobsBoardReader>(builder);
            Rule<ManifestReader>(builder);
            Rule<StageReader>(builder);
            Rule<DesignFacts>(builder);
            Rule<PerformanceReader>(builder);
            Rule<DesignDeskReader>(builder);
            Rule<EngineLinesReader>(builder);
            Rule<EventsReader>(builder);
            Rule<NetworkReader>(builder);
            Rule<RivalReader>(builder);
            Rule<RecordReader>(builder);
            Rule<FlightAftermathReader>(builder);
            Rule<TimelineReader>(builder);
        }

        /// <summary>One instance for the scope, answering to every contract it implements (a rule and its query side are one object).</summary>
        static void Rule<T>(IContainerBuilder builder) => builder.Register<T>(Lifetime.Scoped).AsImplementedInterfaces();
    }
}
