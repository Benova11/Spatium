using System;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Bootstrap;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Meta.Settings;
using Spatium.Services.Assets;
using Spatium.Services.Audio;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using Spatium.Services.Flow;
using Spatium.Services.Runtime;
using Spatium.Services.Settings;
using Spatium.Services.Storage;
using Spatium.Services.Time;
using MessagePipe;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The app-wide composition root — the one place the dependency graph is described.
    /// <para>
    /// A <b>prefab</b> referenced by <c>VContainerSettings</c>, not an object in a scene: VContainer
    /// instantiates it <c>DontDestroyOnLoad</c> before the first scene's <c>Awake</c>, so loading the
    /// sandbox scene cannot destroy the container, and the sandbox scene's <see cref="SandboxLifetimeScope"/>
    /// has a parent to resolve through.
    /// </para>
    /// </summary>
    public sealed class RootLifetimeScope : LifetimeScope
    {
        [Header("Config")]
        [SerializeField] GameFlowConfig _gameFlowConfig;

        protected override void Configure(IContainerBuilder builder)
        {
            RequireReferences();

            RegisterMessaging(builder);
            builder.RegisterInstance(_gameFlowConfig);
            RegisterServices(builder);
            RegisterFlow(builder);
            RegisterBootSequence(builder);

            builder.RegisterEntryPoint<ApplicationController>();
#if SPATIUM_SMOKE
            Installers.SmokeInstaller.RegisterRoot(builder);
#endif
        }

        void RequireReferences()
        {
            if (_gameFlowConfig == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(RootLifetimeScope)} has no {nameof(GameFlowConfig)} assigned. Run Spatium/Setup/Set up project.");
            }
        }

        /// <summary>
        /// Every channel is declared here. Brokers are app-wide so publishers and subscribers in any
        /// scope meet on the same broker; subscriptions are disposed with the scope that made them.
        /// </summary>
        static void RegisterMessaging(IContainerBuilder builder)
        {
            MessagePipeOptions options = builder.RegisterMessagePipe();

            // Simulation domain events (Core structs), forwarded by MessagePipeSimulationEvents.
            builder.RegisterMessageBroker<VehicleCreated>(options);
            builder.RegisterMessageBroker<VehicleDestroyed>(options);
            builder.RegisterMessageBroker<StageSeparated>(options);
            builder.RegisterMessageBroker<EngineStateChanged>(options);
            builder.RegisterMessageBroker<SituationChanged>(options);
            builder.RegisterMessageBroker<WarpRateChanged>(options);
            builder.RegisterMessageBroker<ReferenceBodyChanged>(options);
            builder.RegisterMessageBroker<PartBroken>(options);
            builder.RegisterMessageBroker<TouchedDown>(options);
            builder.RegisterMessageBroker<TouchdownAssessed>(options);
            builder.RegisterMessageBroker<Spatium.Core.VehicleSystems.VehicleSystemEvent>(options);
        }

        static void RegisterServices(IContainerBuilder builder)
        {
            builder.Register<UnityLogService>(Lifetime.Singleton).As<ILogService>();
            builder.Register<UnityTimeProvider>(Lifetime.Singleton).As<ITimeProvider>();
            builder.Register<SystemWallClock>(Lifetime.Singleton).As<IWallClock>();
            builder.Register<UnityAppVersion>(Lifetime.Singleton).As<IAppVersion>();
            builder.Register<UnityBuildIdentity>(Lifetime.Singleton).As<IBuildIdentity>();
            builder.Register<UnityRuntimeEnvironment>(Lifetime.Singleton).As<IRuntimeEnvironment>();
            // The command line and the save root are read once, here (rules §10).
            builder.Register<IStartupOptions>(_ => new StartupOptions(StartupOptionsParser.Parse(Environment.GetCommandLineArgs())), Lifetime.Singleton);
            builder.Register<UnityStoragePaths>(Lifetime.Singleton).As<IStoragePaths>();
            // A line of text being typed has the keyboard (the playtest note, S8 T7): app-wide, so every scene's key adapters see the same answer.
            builder.Register<Spatium.Services.Input.KeyboardCapture>(Lifetime.Singleton)
                .As<Spatium.Services.Input.IKeyboardCapture, Spatium.Services.Input.IKeyboardCaptureControl>();
            // Whether a playtest session is logged, and where (S8 T7): read once, here.
            builder.Register<Spatium.Services.Playtest.IPlaytestOptions>(resolver => new Spatium.Services.Playtest.PlaytestOptions(
                Spatium.Services.Playtest.PlaytestLogPolicy.IsEnabled(resolver.Resolve<IRuntimeEnvironment>().IsAutomatedTestSession,
                    Environment.GetEnvironmentVariable(Spatium.Services.Playtest.PlaytestLogPolicy.EnvironmentVariable)),
                resolver.Resolve<IStoragePaths>().PlaytestDirectory), Lifetime.Singleton);
            builder.Register<UnityApplicationLifetime>(Lifetime.Singleton).As<IApplicationLifetime>();
            // The player's settings (living-vehicle UX §12, S6 T6b): one file under the save root (SPATIUM_SAVE_ROOT isolates a headless run's).
            builder.Register(
                    resolver => new UserSettingsStore(new FileTextStore(resolver.Resolve<IStoragePaths>().SettingsDirectory, ".json"),
                        resolver.Resolve<ILogService>()), Lifetime.Singleton)
                .AsSelf().As<IUserSettings, IUserSettingsWriter, IQuitFinisher>();
            builder.Register<AssetService>(Lifetime.Singleton).As<IAssetService, IAssetServiceInitializer, IAdditiveScenes>();
            builder.Register<StateMachineManager>(Lifetime.Singleton).As<IStateMachineManager, ITickable>();
        }

        static void RegisterFlow(IContainerBuilder builder)
        {
            builder.Register<GameFlowStateMachine>(Lifetime.Singleton).As<IGameFlowStateMachine, IGameFlowStateMachineSetup>();
            builder.Register<BootFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<EntryFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<AssemblyFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<SandboxFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<CompanyFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<IStockVehicles>(resolver => new StockVehicles(resolver.Resolve<GameFlowConfig>().StockVehicles), Lifetime.Singleton);
            builder.Register<DesignWorkspace>(Lifetime.Singleton).As<IDesignWorkspace>();
            builder.Register<FlowRequests>(Lifetime.Singleton).As<IFlowRequests>();
            builder.Register<GameFlowService>(Lifetime.Singleton).As<IGameFlowService, ISessionRequestSource, IAssemblyRequestSource, ISessionRequestUpdate>()
                .As<ICompanyRequestSource>();
        }

        /// <summary>The boot sequence, written out. This list <i>is</i> the startup order.</summary>
        static void RegisterBootSequence(IContainerBuilder builder)
        {
            builder.Register<ApplyEnvironmentMuteCommand>(Lifetime.Singleton);
            builder.Register<InitAssetServiceCommand>(Lifetime.Singleton);
            builder.Register<BuildGameFlowCommand>(Lifetime.Singleton);

            builder.Register<IInitializeCommand>(
                resolver => new InitializeCommand(new IAsyncCommand[]
                {
                    resolver.Resolve<ApplyEnvironmentMuteCommand>(),
                    // The player's settings before any scene reads them (S6 T6b).
                    resolver.Resolve<UserSettingsStore>(),
                    resolver.Resolve<InitAssetServiceCommand>(),
                    resolver.Resolve<BuildGameFlowCommand>(),
                }),
                Lifetime.Singleton);
        }
    }
}
