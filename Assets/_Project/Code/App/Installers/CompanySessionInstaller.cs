using Spatium.App.Saves;
using Spatium.App.Storage;
using Spatium.Company.Session;
using Spatium.Core.Bodies;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Commands;
using Spatium.Services.Input;
using Spatium.Services.Playtest;
using Spatium.Services.Runtime;
using Spatium.Services.Storage;
using Spatium.UI.Company;
using Spatium.UI.Settings;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// A company year in the app (S8 T3): the tracked session and the run to the next stop, the proof service that flies what the year
    /// awaits, the orbital asset registry, the company save (its two sections, in order), the machine of screens, the startup list and
    /// the Board. The rules are <see cref="CompanyRulesInstaller"/>'s, the flight side <see cref="CompanyFlightInstaller"/>'s.
    /// </summary>
    /// <summary>The company scene's screen views (the scene's own components), as one argument.</summary>
    readonly struct CompanyScreenViews
    {
        public CompanyScreenViews(BoardView board, JobsView jobs, RecordView record)
        {
            Board = board;
            Jobs = jobs;
            Record = record;
        }

        public BoardView Board { get; }
        public JobsView Jobs { get; }
        public RecordView Record { get; }
    }

    static class CompanySessionInstaller
    {
        public static void Register(IContainerBuilder builder, CompanyScreenViews views, Spatium.Gameplay.Company.Watch.CompanyBackdropView backdrop)
        {
            // The year: every writer goes through the tracked session; the screens through the commands.
            builder.Register<TrackedCompanySession>(Lifetime.Scoped).As<ICompanySession, ICompanyRevision>();
            builder.Register<YearRun>(Lifetime.Scoped).As<IYearRun, IYearRunReader>();
            builder.Register<ProofService>(Lifetime.Scoped).As<IProofService, IProofActivityReader>();
            builder.Register<ProofPump>(Lifetime.Scoped).As<IProofPump>();
            builder.Register<CompanyCommands>(Lifetime.Scoped).As<ICompanyCommands, ICompanyTimeStep>();

            // What was launched stays, as light records (ADR-0025). Two-body for now: the bodies' oblateness has no asset yet, so no
            // secular drift is modelled (the map's planes will not regress until it has one).
            builder.Register<OrbitalAssetRegistryState>(Lifetime.Scoped);
            builder.Register<OrbitalAssetRegistry>(Lifetime.Scoped).As<IOrbitalAssetRegistry, IOrbitalAssetReader>();
            builder.Register<KeplerOrbitMath>(Lifetime.Scoped).As<IOrbitMath>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<NoSecularDrift>(Lifetime.Scoped).As<ISecularDrift>();
            builder.Register<AssetEphemeris>(Lifetime.Scoped).As<IAssetEphemeris>();
            builder.Register<AssetRecorder>(Lifetime.Scoped).As<IAssetRecorder>();

            // The company save: the save stack's codec over this scope's sections — the company first (a save without one is refused
            // before anything else is restored), then the orbital assets.
            builder.Register<StateShape>(Lifetime.Scoped).As<IStateShape>();
            SaveInstaller.RegisterCompanySaveStack(builder);
            builder.Register<CompanySaveSection>(Lifetime.Scoped);
            builder.Register<OrbitalAssetsSaveSection>(Lifetime.Scoped);
            builder.Register<IFlightSaveSections>(resolver =>
            {
                var sections = new FlightSaveSections();
                sections.Register(resolver.Resolve<CompanySaveSection>());
                sections.Register(resolver.Resolve<OrbitalAssetsSaveSection>());
                return sections;
            }, Lifetime.Scoped);
            builder.Register<CompanySaves>(Lifetime.Scoped).As<ICompanySaves>();
            builder.Register<CompanyAutosave>(Lifetime.Scoped).As<ICompanyAutosave>();
            builder.Register<CompanyResume>(Lifetime.Scoped).As<ICompanyResume>();

            // The screens: Board ⇄ Jobs ⇄ Design ⇄ Watch → Record (rules §4).
            builder.Register<CompanyFlowStateMachine>(Lifetime.Scoped).As<ICompanyFlowStateMachine, ICompanyFlowStateMachineSetup>();
            builder.Register<BoardFlowState>(Lifetime.Scoped).As<ICompanyFlowState>();
            builder.Register<JobsFlowState>(Lifetime.Scoped).As<ICompanyFlowState>();
            builder.Register<DesignFlowState>(Lifetime.Scoped).As<ICompanyFlowState>();
            builder.Register<WatchFlowState>(Lifetime.Scoped).As<ICompanyFlowState>();
            builder.Register<RecordFlowState>(Lifetime.Scoped).As<ICompanyFlowState>();
            builder.Register<CompanyScreenBoard>(Lifetime.Scoped).As<ICompanyScreenReader, ICompanyScreenControl>();
            builder.Register<CompanyFlow>(Lifetime.Scoped).As<ICompanyFlow>();
            builder.Register<CompanyExit>(Lifetime.Scoped).As<ICompanyExit>();

            // The playtest log (S8 T7): one file a session when logging is on, the Null Object when it is off; the recorder turns the
            // screens' facts into its events and answers to each of the small interfaces they report through.
            builder.Register<JsonlPlaytestLog>(Lifetime.Scoped);
            builder.Register<NullPlaytestLog>(Lifetime.Scoped);
            builder.Register<IPlaytestLog>(resolver => resolver.Resolve<IPlaytestOptions>().Enabled
                ? resolver.Resolve<JsonlPlaytestLog>() : (IPlaytestLog)resolver.Resolve<NullPlaytestLog>(), Lifetime.Scoped);
            builder.Register<IPlaytestLogLocation>(resolver => resolver.Resolve<IPlaytestOptions>().Enabled
                ? resolver.Resolve<JsonlPlaytestLog>() : (IPlaytestLogLocation)resolver.Resolve<NullPlaytestLog>(), Lifetime.Scoped);
            builder.Register(_ => PlaytestSettings.Default, Lifetime.Scoped);
            builder.Register<PlaytestCompany>(Lifetime.Scoped);
            builder.Register<PlaytestSession>(Lifetime.Scoped);
            builder.RegisterEntryPoint<PlaytestRecorder>().As<IDecisionFacts, IDeskFacts, IPromptFacts>().As<IFlightWatchFacts, IRecordFacts, INoteFacts>();
            builder.Register<ScreenFacts>(Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Company.Watch.WatchDeskFacts>(Lifetime.Scoped);

            // A first flight watched (S8 T6): the desk that books its go and takes it to the pad, the filing of what it leaves in
            // orbit (owed by the year until it is marked filed), and the stage — the launch scene beside this one, its scope a child of this scope.
            builder.Register<Spatium.Gameplay.Company.Watch.WatchAssetLog>(Lifetime.Scoped).As<Spatium.Gameplay.Company.Watch.IWatchAssetLog>();
            builder.Register<Spatium.Gameplay.Company.Watch.WatchCompanySide>(Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Company.Watch.WatchFlightSide>(Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Company.Watch.WatchFiling>(Lifetime.Scoped).As<Spatium.Gameplay.Company.Watch.IWatchFiling>();
            builder.RegisterEntryPoint<Spatium.Gameplay.Company.Watch.WatchDesk>()
                .As<Spatium.Gameplay.Company.Watch.IWatchDesk, Spatium.Gameplay.Company.Watch.IWatchDeskReader>();
            builder.RegisterComponent(backdrop);
            builder.Register<WatchSceneStage>(Lifetime.Scoped).As<IWatchStage>();
            // Singleton on purpose: the Watch scope (a child) must be handed this scope's own instances, not scoped copies of them.
            builder.Register<Spatium.Gameplay.Company.Watch.WatchCompanyLink>(Lifetime.Singleton);

            // The startup list, written out: the year (new, or from its save), the screens, the proofs the year awaits, then — a new
            // company — its opening flight on the pad at dawn.
            builder.Register<StartCompanyYearCommand>(Lifetime.Scoped);
            builder.Register<BuildCompanyFlowCommand>(Lifetime.Scoped);
            builder.Register<RequestProofsCommand>(Lifetime.Scoped);
            builder.Register<OfferOpeningFlightCommand>(Lifetime.Scoped);
            builder.Register<ICompanyStartCommand>(resolver => new CompanyStartCommand(new IAsyncCommand[]
            {
                resolver.Resolve<StartCompanyYearCommand>(),
                resolver.Resolve<BuildCompanyFlowCommand>(),
                resolver.Resolve<RequestProofsCommand>(),
                resolver.Resolve<OfferOpeningFlightCommand>(),
            }), Lifetime.Scoped);

            // The Board's own working parts (Spatium.Gameplay): its tunables, time as it is shown running, and the map's read model
            // over the orbital registry.
            builder.Register(_ => BoardSettings.Default, Lifetime.Scoped);
            builder.RegisterEntryPoint<TimeRun>().As<ITimeRun, ITimeRunReader>();
            builder.Register<BoardCues>(Lifetime.Scoped).As<IBoardCues>();
            builder.Register<BoardMapSky>(Lifetime.Scoped);
            builder.Register<BoardMapCompany>(Lifetime.Scoped);
            builder.Register<BoardMap>(Lifetime.Scoped).As<IBoardMapReader>();

            // The screens (Spatium.UI): passive views and their presenters over the read models — the Board, Jobs and the Manifest
            // (which also words the Board's two short lists), the Record.
            builder.RegisterComponent(views.Board).As<IBoardView, IBoardListsView, INoteView>().AsSelf();
            builder.RegisterComponent(views.Jobs).As<IJobsView>();
            builder.RegisterComponent(views.Record).As<IRecordView>();
            builder.Register<InputSystemCompanyControls>(Lifetime.Scoped).As<ICompanyInput>();
            // The playtest note (F8) over every company screen: its line lives in the Board's document, outside the Board itself.
            builder.Register<InputSystemNoteControls>(Lifetime.Scoped).As<INoteInput>();
            builder.RegisterEntryPoint<NotePresenter>().AsSelf().As<INoteCommands>();
            // The company screens' numbers as words: one formatter for every screen.
            builder.Register<Spatium.UI.Formatting.CompanyFormatter>(Lifetime.Scoped).As<Spatium.UI.Formatting.ICompanyFormatter>();
            builder.Register<BoardNames>(Lifetime.Scoped);
            builder.Register<BoardReaders>(Lifetime.Scoped);
            builder.Register<BoardLive>(Lifetime.Scoped);
            builder.Register<BoardActions>(Lifetime.Scoped);
            builder.Register<BoardWire>(Lifetime.Scoped).As<IBoardWire>();
            builder.Register<BoardMapPanel>(Lifetime.Scoped).As<IBoardMapPanel>();
            builder.Register<BoardStops>(Lifetime.Scoped).As<IBoardStops>();
            builder.Register<BoardPanels>(Lifetime.Scoped);
            builder.RegisterEntryPoint<BoardPresenter>().AsSelf().As<IBoardCommands>();
            builder.Register<JobsReaders>(Lifetime.Scoped);
            builder.Register<JobsActions>(Lifetime.Scoped);
            builder.RegisterEntryPoint<JobsPresenter>().AsSelf().As<IJobsCommands>();
            builder.Register<RecordReaders>(Lifetime.Scoped);
            builder.Register<RecordActions>(Lifetime.Scoped);
            builder.RegisterEntryPoint<RecordPresenter>().AsSelf().As<IRecordCommands>();
            builder.RegisterEntryPoint<DisplaySettingsPresenter>(
                resolver => new DisplaySettingsPresenter(resolver.Resolve<BoardView>(), resolver.Resolve<Spatium.Services.Settings.IUserSettings>()), Lifetime.Scoped);
        }
    }
}
