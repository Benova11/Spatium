using Spatium.App.Installers;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Propulsion;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Terrain;
using Spatium.Core.Thermal;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Audio;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Company.Watch;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Terrain;
using Spatium.Gameplay.Ui;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Audio;
using Spatium.Services.Commands;
using Spatium.Services.Input;
using Spatium.Services.Rendering;
using Spatium.Services.Time;
using Spatium.UI.Cockpit;
using Spatium.UI.Company;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using System;
using UnityEngine;
using VContainer.Unity;
using VContainer;

namespace Spatium.App
{
    /// <summary>
    /// The composition root of a company flight being watched (S8 T6; year-one UX §5): the launch scene loaded beside the company scene,
    /// its scope a child of <see cref="CompanyLifetimeScope"/> (<see cref="WatchSceneStage"/> parents it). It is the Test Range's flight —
    /// the same simulation, phase for phase, and the same views, registered by the same installer (<see cref="FlightSceneInstaller"/>)
    /// — with four things of its own: the vehicle comes from the block's sheet and its parts from the flight's own catalogue; the
    /// program is the proof's, engaged by <see cref="WatchDirector"/> and by nothing else — no input wrapper is read, so no key reaches
    /// the vehicle; the frame order has the director's camera and the webcast strip where the Test Range has its camera and HUD; and
    /// nothing is saved. The Test Range's HUD, map and menus are registered with the rest and never presented: they stay unbuilt.
    /// </summary>
    public sealed class WatchLifetimeScope : FlightSceneScope
    {
        [Header("Watch")]
        [SerializeField] WatchView _watch;

        protected override void Configure(IContainerBuilder builder)
        {
            FlightSceneAssets scene = RequireScene();
            if (_watch == null)
            {
                throw new InvalidOperationException($"{nameof(WatchLifetimeScope)} is missing its Watch view. Run Spatium/Setup/Build watch scene.");
            }

            FlightSceneInstaller.RegisterData(builder, scene);
            FlightSceneInstaller.RegisterSimulation(builder, scene);
            FlightSceneInstaller.RegisterPresentation(builder, scene);
            RegisterCompany(builder);
            RegisterFlight(builder, scene);
            RegisterScreen(builder);
            RegisterFrameOrder(builder);
            RegisterStartup(builder);

            builder.RegisterEntryPoint<SandboxLoop>();
            builder.RegisterEntryPoint<SandboxSessionController>();
        }

        /// <summary>
        /// The company's side, taken through its one link (<see cref="WatchCompanyLink"/>) and registered here as the instances they
        /// are: asked of the parent scope directly, each scoped service would come back as a new copy made for this scope.
        /// </summary>
        void RegisterCompany(IContainerBuilder builder)
        {
            if (Parent == null || Parent.Container == null || !Parent.Container.TryResolve(out WatchCompanyLink link))
            {
                throw new InvalidOperationException($"{nameof(WatchLifetimeScope)} opens under the company scene's scope ({nameof(WatchSceneStage)} parents it).");
            }

            builder.RegisterInstance(link.Desk).As<IWatchDesk, IWatchDeskReader>();
            builder.RegisterInstance(link.Proofs);
            builder.RegisterInstance(link.Commands);
            builder.RegisterInstance(link.Overview);
            builder.RegisterInstance(link.Calendar);
            builder.RegisterInstance(link.Settings);
            builder.Register<Spatium.UI.Formatting.ICompanyFormatter>(_ => new Spatium.UI.Formatting.CompanyFormatter(link.CompanyCalendar), Lifetime.Scoped);
        }

        /// <summary>
        /// What the watched flight puts in the flight scene's place (the later registration answers: VContainer's rule): the session's
        /// request, the parts, the program and the art come from the watch desk; the clock starts on the company's day.
        /// </summary>
        static void RegisterFlight(IContainerBuilder builder, FlightSceneAssets scene)
        {
            builder.Register<WatchSessionRequest>(Lifetime.Scoped).As<ISessionRequestSource>();
            builder.Register<WatchPartCatalog>(Lifetime.Scoped).As<IPartCatalog>();
            builder.Register<WatchAscentProgram>(Lifetime.Scoped).As<IAscentProgramSource>();
            builder.Register<WatchPartVisuals>(Lifetime.Scoped).As<IPartVisualLibrary>();
            builder.Register(resolver =>
            {
                IWatchDeskReader desk = resolver.Resolve<IWatchDeskReader>();
                var state = new UniverseState { Seed = 1 };
                state.Restore(resolver.Resolve<IWatchCalendar>().SceneTime(desk.Ticket != null ? desk.Ticket.Record.DayOfYear : 0), 0, 0);
                return state;
            }, Lifetime.Scoped);

            builder.Register<EngineShutdown>(Lifetime.Scoped).As<IEngineShutdown>();
            builder.Register<WatchFlightServices>(Lifetime.Scoped);
            builder.Register<WatchSimulation>(Lifetime.Scoped).As<IWatchSimulation>();
            builder.Register<WatchDirector>(Lifetime.Scoped).AsSelf().As<IWatchFlight, IWatchCommands>();
            builder.Register<WatchReadout>(Lifetime.Scoped).AsSelf().As<IWatchReadout>();

            // The director's shots, one table (the manual override cycles it in this order).
            builder.Register<DirectorCameraSources>(Lifetime.Scoped);
            builder.Register(_ => new DirectorShotTable(new PadWideShot(), new TrackingShot(), new ChaseShot(), new OnboardShot(), new NoseShot(), new LimbShot(),
                new ReleaseShot()), Lifetime.Scoped);
            builder.Register<DirectorCamera>(Lifetime.Scoped).AsSelf().As<ICameraPose, ICameraProjection, IDirectorCameraCommands>();
        }

        void RegisterScreen(IContainerBuilder builder)
        {
            builder.RegisterComponent(_watch);
            builder.Register<InputSystemWatchControls>(Lifetime.Scoped).As<IWatchInput>();
            builder.Register<WatchScreenFlight>(Lifetime.Scoped);
            builder.Register<WatchScreenCompany>(Lifetime.Scoped);
            builder.Register<WatchPresenter>(Lifetime.Scoped).AsSelf().As<IWatchScreenCommands>();
        }

        /// <summary>
        /// The frame order, written out: the director (flies the flight and sets the playback: what it does is seen this frame) → focus
        /// (moves the origin) → sky → the Sun at the focus and its light on the effects → the sea → the launch site and its floodlights →
        /// vehicles (then their plumes' light, the pad's steam, the exhaust column) → terrain streaming → the director's camera → the
        /// entry glow (a stage falling back) → the exposure → terrain patches, vegetation and rocks (read the camera's place) → the
        /// strip's read-out → the Watch screen → audio (last: it reads the camera pose).
        /// </summary>
        static void RegisterFrameOrder(IContainerBuilder builder)
        {
            builder.Register(
                resolver => new FramePresenterOrder(
                    resolver.Resolve<WatchDirector>(),
                    resolver.Resolve<AudioVolumePresenter>(),
                    resolver.Resolve<FocusPresenter>(),
                    resolver.Resolve<SkyPresenter>(),
                    resolver.Resolve<SunShadowPresenter>(),
                    resolver.Resolve<FocusSunlight>(),
                    resolver.Resolve<AirLightPresenter>(),
                    resolver.Resolve<Spatium.Gameplay.Sea.OceanPresenter>(),
                    resolver.Resolve<LaunchSitePresenter>(),
                    resolver.Resolve<PadLightsPresenter>(),
                    resolver.Resolve<VehiclesPresenter>(),
                    resolver.Resolve<PlumeLightPresenter>(),
                    resolver.Resolve<LaunchCloudPresenter>(),
                    resolver.Resolve<ExhaustColumnPresenter>(),
                    resolver.Resolve<TerrainStreamingPresenter>(),
                    resolver.Resolve<DirectorCamera>(),
                    resolver.Resolve<Spatium.Gameplay.Entry.EntryEffectsPresenter>(),
                    resolver.Resolve<ExposureOperator>(),
                    resolver.Resolve<TerrainPresenter>(),
                    resolver.Resolve<SiteVegetationPresenter>(),
                    resolver.Resolve<RockPresenter>(),
                    resolver.Resolve<WatchReadout>(),
                    resolver.Resolve<WatchPresenter>(),
                    resolver.Resolve<FlightAudioPresenter>(),
                    resolver.Resolve<FlightAudioEvents>()),
                Lifetime.Scoped);
        }

        /// <summary>
        /// The startup list, written out (rules §3): sky → graphics quality → part and effect art → terrain (the launch body's height data,
        /// before anything stands on it) → launch pad → the block's vehicle on it → its terrain awaited → warm view pools. No cockpit
        /// interiors, no mission target, no saves.
        /// </summary>
        static void RegisterStartup(IContainerBuilder builder)
        {
            builder.Register<InitializeSkyCommand>(Lifetime.Scoped);
            builder.Register<ApplyGraphicsQualityCommand>(Lifetime.Scoped);
            builder.Register<LoadTerrainCommand>(Lifetime.Scoped);
            builder.Register<SpawnLaunchVehicleCommand>(Lifetime.Scoped);
            builder.Register<AwaitVehicleTerrainCommand>(Lifetime.Scoped);
            builder.Register<WarmVehicleViewsCommand>(Lifetime.Scoped);
            builder.Register<WarmTerrainViewsCommand>(Lifetime.Scoped);
            builder.Register(
                resolver => new SandboxStartOrder(
                    resolver.Resolve<InitializeSkyCommand>(),
                    resolver.Resolve<ApplyGraphicsQualityCommand>(),
                    resolver.Resolve<PartVisualLibrary>(),
                    resolver.Resolve<EffectVisualLibrary>(),
                    resolver.Resolve<LoadTerrainCommand>(),
                    resolver.Resolve<LaunchSiteViewFactory>(),
                    resolver.Resolve<SpawnLaunchVehicleCommand>(),
                    resolver.Resolve<AwaitVehicleTerrainCommand>(),
                    resolver.Resolve<WarmVehicleViewsCommand>(),
                    resolver.Resolve<WarmTerrainViewsCommand>()),
                Lifetime.Scoped);
            builder.Register<SandboxStartCommand>(Lifetime.Scoped).As<ISandboxStartCommand>();
        }
    }
}
