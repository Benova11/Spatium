using System;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Terrain;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.App.Installers;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Commands;
using Spatium.Services.Input;
using Spatium.Services.Rendering;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The sandbox scene's composition root: everything that lives as long as a sandbox session — the pure
    /// simulation and its phases, the floating origin, scene views, camera and controllers. Parented to
    /// <see cref="RootLifetimeScope"/> through <c>VContainerSettings</c>. The scene and these references are
    /// written by <c>SandboxSceneBuilder</c> (Spatium / Setup / Set up project).
    /// </summary>
    public sealed class SandboxLifetimeScope : LifetimeScope
    {
        /// <summary>Radius of the pad's flat ground around the launch site, metres.</summary>
        const double PadRadiusMetres = 200.0;

        [Header("Data")]
        [SerializeField] UniverseAsset _universe;
        [SerializeField] PartLibraryAsset _partLibrary;
        [SerializeField] VehicleBlueprintAsset _launchVehicle;
        [SerializeField] CameraRigSettings _cameraRig;
        [SerializeField] FlightControlSettings _flightControl;
        [SerializeField] MapSettings _mapSettings;

        [Header("Scene")]
        [SerializeField] HdrpSkyRenderer _sky;
        [SerializeField] CameraView _camera;
        [SerializeField] VehicleRoot _vehicleRoot;
        [SerializeField] MapView _map;
        [SerializeField] LaunchSiteView _launchSite;

        [Header("HUD")]
        [SerializeField] HudSettings _hudSettings;
        [SerializeField] FlightHudView _hud;
        [SerializeField] MapOverlayView _mapOverlay;

        protected override void Configure(IContainerBuilder builder)
        {
            RequireReferences();

            RegisterData(builder);
            RegisterSimulation(builder);
            RegisterPresentation(builder);
            RegisterStartup(builder);

            builder.RegisterEntryPoint<SandboxLoop>();
            builder.RegisterEntryPoint<SandboxSessionController>();
        }

        void RequireReferences()
        {
            if (_universe == null || _partLibrary == null || _launchVehicle == null || _cameraRig == null || _flightControl == null
                || _mapSettings == null || _sky == null || _camera == null || _vehicleRoot == null || _map == null || _launchSite == null
                || _hudSettings == null || _hud == null || _mapOverlay == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(SandboxLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }
        }

        void RegisterData(IContainerBuilder builder)
        {
            builder.RegisterInstance(_universe);
            builder.RegisterInstance(_partLibrary);
            builder.RegisterInstance(_launchVehicle);
            builder.RegisterInstance(_cameraRig);
            builder.RegisterInstance(_flightControl);
            builder.RegisterInstance(_mapSettings);

            // Definitions cross into Core as plain records, built once by the mappers (rules §9).
            builder.Register<IBodyCatalog>(_ => BodyDefinitionMapper.ToCatalog(_universe), Lifetime.Scoped);
            builder.Register<IPartCatalog>(_ => VehicleDefinitionMapper.ToCatalog(_partLibrary), Lifetime.Scoped);
            builder.Register<BodyPresentationCatalog>(Lifetime.Scoped).As<IBodyPresentationCatalog>();
            builder.Register<SolarSystem>(Lifetime.Scoped).As<ISolarSystem>();
        }

        void RegisterSimulation(IContainerBuilder builder)
        {
            builder.RegisterInstance(SimulationSettings.Default);
            builder.Register(_ => new UniverseState { Seed = 1, Time = _universe.StartTime }, Lifetime.Scoped);
            builder.Register<UniverseReader>(Lifetime.Scoped).As<IUniverseReader>();
            builder.Register<SimulationClock>(Lifetime.Scoped).As<ISimulationClock, ISimulationClockControl, ISimulationClockDriver>();
            builder.Register<MessagePipeSimulationEvents>(Lifetime.Scoped).As<ISimulationEventSink>();

            builder.Register<KeplerOrbitMath>(Lifetime.Scoped).As<IOrbitMath>();
            builder.Register<KeplerEphemeris>(Lifetime.Scoped).As<IEphemeris>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<PatchedConicsGravityModel>(Lifetime.Scoped).As<IGravityModel>();
            builder.Register<TrajectoryPredictor>(Lifetime.Scoped).As<ITrajectoryPredictor>();
            builder.Register<TrajectorySampler>(Lifetime.Scoped).As<ITrajectorySampler>();

            builder.Register<MassPropertiesCalculator>(Lifetime.Scoped).As<IMassProperties>();
            builder.Register<VehicleTopology>(Lifetime.Scoped).As<IVehicleTopology>();
            builder.Register<PropellantSource>(Lifetime.Scoped).As<IPropellantSource>();
            builder.Register<SeparationService>(Lifetime.Scoped).As<ISeparationService>();
            builder.Register<StagingService>(Lifetime.Scoped).As<IStagingService>();
            builder.Register<VehicleFactory>(Lifetime.Scoped).As<IVehicleFactory>();
            builder.Register<VehicleTelemetry>(Lifetime.Scoped).As<IVehicleTelemetry>();
            builder.Register<VehicleModuleQuery>(Lifetime.Scoped).As<IVehicleModuleQuery>();
            builder.Register<ControlInputBuffer>(Lifetime.Scoped).As<IControlInputBuffer>();

            builder.RegisterInstance(AttitudeControllerSettings.Default);
            builder.Register<AttitudeController>(Lifetime.Scoped).As<IAttitudeController>();
            builder.Register<AttitudeTargetTable>(Lifetime.Scoped).As<IAttitudeTargetTable>();
            builder.Register<TorqueActuators>(Lifetime.Scoped).As<ITorqueActuators>();
            builder.Register<VacuumAmbient>(Lifetime.Scoped).As<IAmbientConditions>();

            builder.Register<ILaunchSite>(_ => BodyDefinitionMapper.ToLaunchSite(_universe), Lifetime.Scoped);
            builder.Register<ITerrainModel>(
                resolver => new SphericalTerrain(resolver.Resolve<IBodyCatalog>(), Array.Empty<BodySurfaceHeight>(),
                    new[] { resolver.Resolve<ILaunchSite>() }, PadRadiusMetres),
                Lifetime.Scoped);
            builder.Register<VehicleExtents>(Lifetime.Scoped).As<IVehicleExtents>();
            builder.Register<PadPlacement>(Lifetime.Scoped).As<IPadPlacement>();
            builder.Register<OrbitReader>(Lifetime.Scoped).As<IOrbitReader>();
            builder.Register<GravityTurnGuidance>(Lifetime.Scoped).As<IAscentGuidance>();

            builder.RegisterInstance(RailsSettings.Default);
            builder.RegisterInstance(ContactSettings.Default);
            builder.Register<SurfaceHold>(Lifetime.Scoped).As<IVehicleHold>();
            builder.Register<RailsFloor>(Lifetime.Scoped).As<IRailsFloor>();
            builder.Register<RailsHandoff>(Lifetime.Scoped).As<IRailsHandoff>();
            builder.Register<ReferenceFrameHandoff>(Lifetime.Scoped).As<IReferenceFrameHandoff>();
            builder.Register<NullWarpEventSchedule>(Lifetime.Scoped).As<IWarpEventSchedule>();
            builder.Register<RailsPolicy>(Lifetime.Scoped).As<IRailsPolicy>();
            builder.Register<WarpLimits>(Lifetime.Scoped).As<IWarpLimits>();

            builder.Register<ControlPhase>(Lifetime.Scoped);
            builder.Register<RailsHandoffPhase>(Lifetime.Scoped);
            builder.Register<PropulsionPhase>(Lifetime.Scoped);
            builder.Register<GravityPhase>(Lifetime.Scoped);
            builder.Register<ContactPhase>(Lifetime.Scoped);
            builder.Register<IntegrationPhase>(Lifetime.Scoped);
            builder.Register<CoastPhase>(Lifetime.Scoped);
            builder.Register<ReferenceFramePhase>(Lifetime.Scoped);

            // The phase order, written out (rules §11.2). This list is the simulation step.
            builder.Register<System.Collections.Generic.IReadOnlyList<ISimulationPhase>>(
                resolver => new ISimulationPhase[]
                {
                    resolver.Resolve<ControlPhase>(),
                    resolver.Resolve<RailsHandoffPhase>(),
                    resolver.Resolve<PropulsionPhase>(),
                    resolver.Resolve<GravityPhase>(),
                    resolver.Resolve<ContactPhase>(),
                    resolver.Resolve<IntegrationPhase>(),
                    resolver.Resolve<CoastPhase>(),
                    resolver.Resolve<ReferenceFramePhase>(),
                },
                Lifetime.Scoped);

            builder.Register<SimulationCoordinator>(Lifetime.Scoped).As<ISimulationCoordinator>();
        }

        void RegisterPresentation(IContainerBuilder builder)
        {
            builder.RegisterComponent(_sky).As<ISkyRenderer>();
            builder.RegisterComponent(_camera);
            builder.RegisterComponent(_vehicleRoot);
            builder.RegisterComponent(_map);
            builder.RegisterComponent(_launchSite);

            builder.Register<InputSystemControls>(Lifetime.Scoped).As<IFlightInput, ISessionInput, ICameraInput>();
            builder.Register<FloatingOrigin>(Lifetime.Scoped).As<IFloatingOrigin, IFloatingOriginControl>();
            builder.Register<SessionGate>(Lifetime.Scoped).As<ISessionGate, ISessionGateControl>();

            builder.Register<PartVisualLibrary>(Lifetime.Scoped).AsSelf().As<IPartVisualLibrary>();
            builder.Register<VehicleViewFactory>(Lifetime.Scoped).As<IVehicleViewFactory>();

            builder.Register<FlightControlPresenter>(Lifetime.Scoped).AsSelf().As<IFlightControlState, IFlightCommands, IAutopilot>();
            builder.Register<WarpPresenter>(Lifetime.Scoped).AsSelf().As<IWarpCommands, IWarpLadder>();
            builder.Register<FocusPresenter>(Lifetime.Scoped).AsSelf().As<ICameraFocus>();
            builder.Register<LaunchSiteFrame>(Lifetime.Scoped).As<ILaunchSiteFrame>();
            builder.Register<LaunchSitePresenter>(Lifetime.Scoped);
            builder.Register<SkyPresenter>(Lifetime.Scoped);
            builder.Register<VehiclesPresenter>(Lifetime.Scoped);
            builder.Register<OrbitCameraPresenter>(Lifetime.Scoped).AsSelf().As<ICameraCommands>();
            builder.Register<MapInputs>(Lifetime.Scoped);
            builder.Register<MapTrajectory>(Lifetime.Scoped).As<IMapTrajectory>();
            builder.Register<MapPresenter>(Lifetime.Scoped).AsSelf().As<IViewMode, IViewModeCommands, IMapReadModel>();
            HudInstaller.Register(builder, _hudSettings, _hud, _mapOverlay);

            // The presentation order, written out: input → focus (moves the origin) → sky → vehicles → map → camera
            // → HUD read models (model, then alerts, which read it) → UI. Input is written this frame and read by the
            // next simulation step.
            builder.Register<System.Collections.Generic.IReadOnlyList<IFramePresenter>>(
                resolver => new IFramePresenter[]
                {
                    resolver.Resolve<WarpPresenter>(),
                    resolver.Resolve<FlightControlPresenter>(),
                    resolver.Resolve<FocusPresenter>(),
                    resolver.Resolve<SkyPresenter>(),
                    resolver.Resolve<LaunchSitePresenter>(),
                    resolver.Resolve<VehiclesPresenter>(),
                    resolver.Resolve<MapPresenter>(),
                    resolver.Resolve<OrbitCameraPresenter>(),
                    resolver.Resolve<FlightHudModel>(),
                    resolver.Resolve<AlertFeed>(),
                    resolver.Resolve<FlightHudPresenter>(),
                    resolver.Resolve<MapOverlayPresenter>(),
                },
                Lifetime.Scoped);
        }

        /// <summary>The session's startup sequence, written out (rules §3).</summary>
        static void RegisterStartup(IContainerBuilder builder)
        {
            builder.Register<SpawnLaunchVehicleCommand>(Lifetime.Scoped);
            builder.Register<ISandboxStartCommand>(
                resolver => new SandboxStartCommand(new IAsyncCommand[]
                {
                    resolver.Resolve<PartVisualLibrary>(),
                    resolver.Resolve<SpawnLaunchVehicleCommand>(),
                }),
                Lifetime.Scoped);
        }
    }
}
