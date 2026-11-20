using System;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Bootstrap;
using Spatium.Gameplay.Flow;
using Spatium.Services.Assets;
using Spatium.Services.Audio;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using Spatium.Services.Flow;
using Spatium.Services.Runtime;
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
        }

        static void RegisterServices(IContainerBuilder builder)
        {
            builder.Register<UnityLogService>(Lifetime.Singleton).As<ILogService>();
            builder.Register<UnityTimeProvider>(Lifetime.Singleton).As<ITimeProvider>();
            builder.Register<UnityRuntimeEnvironment>(Lifetime.Singleton).As<IRuntimeEnvironment>();
            builder.Register<AssetService>(Lifetime.Singleton).As<IAssetService, IAssetServiceInitializer>();
            builder.Register<StateMachineManager>(Lifetime.Singleton).As<IStateMachineManager, ITickable>();
        }

        static void RegisterFlow(IContainerBuilder builder)
        {
            builder.Register<GameFlowStateMachine>(Lifetime.Singleton).As<IGameFlowStateMachine, IGameFlowStateMachineSetup>();
            builder.Register<BootFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<SandboxFlowState>(Lifetime.Singleton).As<IGameFlowState>();
            builder.Register<GameFlowService>(Lifetime.Singleton).As<IGameFlowService>();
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
                    resolver.Resolve<InitAssetServiceCommand>(),
                    resolver.Resolve<BuildGameFlowCommand>(),
                }),
                Lifetime.Singleton);
        }
    }
}
