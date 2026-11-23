using System;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Terrain;
using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Core.Recovery;
using Spatium.Core.Thermal;
using Spatium.Gameplay.Audio;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Cockpit;
using Spatium.App.Installers;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Terrain;
using Spatium.Gameplay.Ui;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Services.Audio;
using Spatium.Services.Commands;
using Spatium.Services.Input;
using Spatium.Services.Rendering;
using Spatium.Services.Time;
using Spatium.UI.Cockpit;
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
        [Header("Data")]
        [SerializeField] UniverseAsset _universe;
        [SerializeField] PartLibraryAsset _partLibrary;
        [SerializeField] SimulationSettingsAsset _simulation;
        [SerializeField] CameraRigSettings _cameraRig;
        [SerializeField] FlightControlSettings _flightControl;
        [SerializeField] MapSettings _mapSettings;
        [SerializeField] PlanningSettingsAsset _planningSettings;
        [SerializeField] ScenePresentationSettings _scenePresentation;
        [SerializeField] SkySettings _skySettings;
        [SerializeField] GraphicsQualityTier _graphicsQuality;
        [SerializeField] LaunchFacilityLibraryAsset _launchFacilities;
        [SerializeField] VehicleEffectsAsset _vehicleEffects;
        [SerializeField] TerrainSettings _terrain;
        [SerializeField] CockpitSettings _cockpit;
        [SerializeField] Spatium.Gameplay.Entry.EntryEffectsSettings _entryEffects;
        [SerializeField] Spatium.Gameplay.Sea.OceanSettings _ocean;

        [Header("Scene")]
        [SerializeField] HdrpSkyRenderer _sky;
        [SerializeField] HdrpGraphicsQualityService _graphicsQualityService;
        [SerializeField] CameraView _camera;
        [SerializeField] VehicleRoot _vehicleRoot;
        [SerializeField] MapView _map;
        [SerializeField] LaunchSiteView _launchSite;

        [Header("HUD")]
        [SerializeField] HudSettings _hudSettings;
        [SerializeField] FlightHudView _hud;
        [SerializeField] MapOverlayView _mapOverlay;
        [SerializeField] FlightMenuView _flightMenu;
        [SerializeField] PlanningHudView _planningHud;
        [SerializeField] MapPlanningView _mapPlanning;
        [SerializeField] ProgramHudView _programHud;
        [SerializeField] LandingHudView _landingHud;
        [SerializeField] EntryHudView _entryHud;
        [SerializeField] CockpitPanelView _cockpitPanel;

        [Header("Audio")]
        [SerializeField] FlightAudioSettings _flightAudioSettings;
        [SerializeField] UnityAudioService _audio;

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
            if (_universe == null || _partLibrary == null || _simulation == null || _cameraRig == null || _flightControl == null
                || _mapSettings == null || _planningSettings == null || _planningHud == null || _mapPlanning == null || _scenePresentation == null || _skySettings == null || _graphicsQuality == null || _launchFacilities == null
                || _vehicleEffects == null || _terrain == null || _graphicsQualityService == null || _sky == null || _camera == null || _vehicleRoot == null || _map == null || _launchSite == null
                || _hudSettings == null || _hud == null || _mapOverlay == null || _flightMenu == null || _programHud == null || _landingHud == null || _flightAudioSettings == null || _audio == null
                || _cockpit == null || _cockpitPanel == null || _entryHud == null || _entryEffects == null || _ocean == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(SandboxLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }
        }

        void RegisterData(IContainerBuilder builder)
        {
            builder.RegisterInstance(_universe);
            builder.RegisterInstance(_partLibrary);
            builder.RegisterInstance(_cameraRig);
            builder.RegisterInstance(_flightControl);
            builder.RegisterInstance(_mapSettings);
            builder.RegisterInstance(_scenePresentation);
            builder.RegisterInstance(_skySettings);
            builder.RegisterInstance(_graphicsQuality);
            builder.RegisterInstance(_launchFacilities);
            builder.RegisterInstance(_vehicleEffects);

            // Definitions cross into Core as plain records, built once by the mappers (rules §9).
            builder.Register<IBodyCatalog>(_ => BodyDefinitionMapper.ToCatalog(_universe), Lifetime.Scoped);
            builder.Register<IPartCatalog>(_ => VehicleDefinitionMapper.ToCatalog(_partLibrary), Lifetime.Scoped);
            builder.Register<BodyPresentationCatalog>(Lifetime.Scoped).As<IBodyPresentationCatalog>();
            builder.Register<SolarSystem>(Lifetime.Scoped).As<ISolarSystem>();
        }

        void RegisterSimulation(IContainerBuilder builder)
        {
            // The simulation's tunables come from their asset (rules §9), mapped into Core's records once.
            builder.RegisterInstance(_simulation.ToSimulationSettings());
            builder.Register(_ =>
            {
                var state = new UniverseState { Seed = 1 };
                state.Restore(_universe.StartTime, 0, 0);
                return state;
            }, Lifetime.Scoped);
            builder.Register<UniverseReader>(Lifetime.Scoped).As<IUniverseReader>();
            builder.Register<SimulationClock>(Lifetime.Scoped).As<ISimulationClock, ISimulationClockControl, ISimulationClockDriver>();
            builder.Register<MessagePipeSimulationEvents>(Lifetime.Scoped).As<ISimulationEventSink, ISimulationEventQueue>();

            builder.Register<KeplerOrbitMath>(Lifetime.Scoped).As<IOrbitMath>();
            builder.Register<KeplerEphemeris>(Lifetime.Scoped).As<IEphemeris>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<PatchedConicsGravityModel>(Lifetime.Scoped).As<IGravityModel>();
            // Prediction and planning (Sprint 4 T2), their tunables from the planning asset (one home).
            PlanningInstaller.RegisterSettings(builder, _planningSettings);
            PlanningInstaller.RegisterCore(builder);
            builder.RegisterInstance(_flightControl.NodeExecution);

            builder.Register<MassPropertiesCalculator>(Lifetime.Scoped).As<IMassProperties, IPartMassDistribution>();
            builder.Register<VehicleTopology>(Lifetime.Scoped).As<IVehicleTopology>();
            builder.Register<PropellantSource>(Lifetime.Scoped).As<IPropellantSource>();
            builder.Register<StatePointRecentring>(Lifetime.Scoped).As<IStatePointRecentring>();
            builder.Register<SeparationService>(Lifetime.Scoped).As<ISeparationService>();
            builder.Register<StagingService>(Lifetime.Scoped).As<IStagingService>();
            // The staging rules (UX return-and-entry §3): the Control phase applies them, the HUD reads the next request from them.
            builder.RegisterInstance(_flightControl.Staging);
            builder.Register<DepartingStage>(Lifetime.Scoped).As<IDepartingStage>();
            builder.Register<StagingRules>(Lifetime.Scoped).As<IStagingRules, IStagingReadout>();
            builder.Register<StageRoles>(Lifetime.Scoped).As<IStageRoles>();
            builder.Register<VehicleFactory>(Lifetime.Scoped).As<IVehicleFactory>();
            builder.Register<VehicleTelemetry>(Lifetime.Scoped).As<IVehicleTelemetry>();
            builder.Register<VehicleModuleQuery>(Lifetime.Scoped).As<IVehicleModuleQuery>();
            builder.Register<ControlInputBuffer>(Lifetime.Scoped).AsSelf().As<IControlInputBuffer>();

            builder.RegisterInstance(_simulation.ToAttitudeControllerSettings());
            builder.Register<AttitudeSlewLimiter>(Lifetime.Scoped).As<IAttitudeSlewLimiter>();
            builder.Register<AttitudeController>(Lifetime.Scoped).As<IAttitudeController>();
            builder.Register<AttitudeTargetTable>(Lifetime.Scoped).As<IAttitudeTargetTable>();
            builder.Register<TorqueActuators>(Lifetime.Scoped).As<ITorqueActuators>();
            builder.Register<LayeredAtmosphereModel>(Lifetime.Scoped).As<IAtmosphereModel>();
            builder.Register<AtmosphericAmbient>(Lifetime.Scoped).As<IAmbientConditions>();
            builder.Register<FlightConditionsCalculator>(Lifetime.Scoped).As<IFlightConditions>();
            builder.Register<StackShadowing>(Lifetime.Scoped).As<IStackShadowing>();
            builder.Register<HeatShieldWake>(Lifetime.Scoped).As<IHeatShieldWake>();
            builder.Register<EntryFitRule>(Lifetime.Scoped).As<IEntryCorridorRule>();
            builder.Register<EntryPredictor>(Lifetime.Scoped).As<IEntryPredictor>();
            builder.Register<ParachuteReadouts>(Lifetime.Scoped).As<IParachuteReadouts>();
            builder.Register<EntryReadouts>(Lifetime.Scoped).As<IEntryReadouts>();

            builder.Register<ILaunchSite>(_ => BodyDefinitionMapper.ToLaunchSite(_universe), Lifetime.Scoped);
            // The ground: each body's DEM where it has one and it has loaded (TerrainLoader: the launch body at start, the rest when
            // first reached), else the analytic sphere with the launch pad (the Earth).
            builder.Register<HeightFieldRegistry>(Lifetime.Scoped).As<IHeightFieldSource, IHeightFieldRegistry>();
            builder.Register<HeightGridDecoder>(Lifetime.Scoped).As<IHeightGridDecoder>();
            // The sea: each body's land/sea mask where it has one (the Earth's, M5 brief §G), loaded with its terrain.
            builder.Register<LandSeaMaskRegistry>(Lifetime.Scoped).As<ILandSeaMaskSource, ILandSeaMaskRegistry>();
            builder.Register<LandSeaMaskDecoder>(Lifetime.Scoped).As<ILandSeaMaskDecoder>();
            builder.Register<TerrainLoader>(Lifetime.Scoped).As<ITerrainLoader>();
            builder.Register<ITerrainModel>(
                resolver => new LandSeaTerrain(
                    new HeightFieldTerrain(resolver.Resolve<IBodyCatalog>(), resolver.Resolve<IHeightFieldSource>(),
                        new SphericalTerrain(resolver.Resolve<IBodyCatalog>(), Array.Empty<BodySurfaceHeight>(),
                            new[] { resolver.Resolve<ILaunchSite>() }, _simulation.PadRadius)),
                    resolver.Resolve<ILandSeaMaskSource>()),
                Lifetime.Scoped);
            builder.Register<SurfaceQuery>(Lifetime.Scoped).As<ISurfaceQuery>();
            builder.Register<VehicleExtents>(Lifetime.Scoped).As<IVehicleExtents>();
            builder.Register<VehicleSupport>(Lifetime.Scoped).As<IVehicleSupport>();
            builder.Register<PadPlacement>(Lifetime.Scoped).As<IPadPlacement>();
            builder.Register<OrbitReader>(Lifetime.Scoped).As<IOrbitReader>();
            builder.Register<PoweredExplicitGuidance>(Lifetime.Scoped).As<IPoweredGuidance>();
            builder.Register<AscentInsertion>(Lifetime.Scoped).As<IAscentInsertion>();
            builder.Register<GravityTurnGuidance>(Lifetime.Scoped).As<IAscentGuidance>();
            builder.Register<AscentProgram>(Lifetime.Scoped);

            // The flight programs, one table (one program flies a vehicle at a time): ascent, node execution, descent (Sprint 4 T4).
            builder.RegisterInstance(_flightControl.Descent);
            builder.Register<CutOffForecaster>(Lifetime.Scoped).As<ICutOffForecast>();
            builder.Register<AttitudeAuthority>(Lifetime.Scoped).As<IAttitudeAuthority>();
            builder.Register<ProgramVehicleServices>(Lifetime.Scoped);
            builder.Register<DescentEnvironment>(Lifetime.Scoped);
            builder.Register<BrakingGuidance>(Lifetime.Scoped).As<IBrakingGuidance>();
            builder.Register<NodeExecutionProgram>(Lifetime.Scoped);
            // DESCENT: engage checks, site frame, PDI prediction and one strategy per phase in its table (S4 T11 split).
            builder.Register<DescentThrust>(Lifetime.Scoped).As<IDescentThrust>();
            builder.Register<DescentSiteGeometry>(Lifetime.Scoped).As<IDescentSiteGeometry>();
            builder.Register<PdiPredictor>(Lifetime.Scoped).As<IPdiPredictor>();
            builder.Register<DescentAvailability>(Lifetime.Scoped).As<IDescentAvailability>();
            builder.Register<DescentEngagement>(Lifetime.Scoped).As<IDescentEngagement>();
            builder.Register<DescentArmedPhase>(Lifetime.Scoped);
            builder.Register<DescentBrakingPhase>(Lifetime.Scoped);
            builder.Register<DescentApproachPhase>(Lifetime.Scoped);
            builder.Register<DescentTerminalPhase>(Lifetime.Scoped);
            builder.Register<DescentContactPhase>(Lifetime.Scoped);
            builder.Register<DescentLandedPhase>(Lifetime.Scoped);
            builder.Register<IDescentPhaseTable>(
                resolver => new DescentPhaseTable(new IDescentPhase[]
                {
                    resolver.Resolve<DescentArmedPhase>(), resolver.Resolve<DescentBrakingPhase>(), resolver.Resolve<DescentApproachPhase>(),
                    resolver.Resolve<DescentTerminalPhase>(), resolver.Resolve<DescentContactPhase>(), resolver.Resolve<DescentLandedPhase>(),
                }),
                Lifetime.Scoped);
            builder.Register<DescentProgram>(Lifetime.Scoped);
            // Sprint 5 T4: ASCENT from a surface, ENTRY, the return planners, the mission record and the checkpoints.
            ReturnInstaller.Register(builder, _flightControl);
            builder.Register<IFlightProgramTable>(
                resolver => new FlightProgramTable(new IFlightProgram[]
                {
                    resolver.Resolve<AscentProgram>(), resolver.Resolve<NodeExecutionProgram>(), resolver.Resolve<DescentProgram>(),
                    resolver.Resolve<SurfaceAscentProgram>(), resolver.Resolve<EntryProgram>(),
                }),
                Lifetime.Scoped);
            builder.Register<FlightComputer>(Lifetime.Scoped).As<IFlightComputer>();
            builder.RegisterInstance<IProgramTakeoverRules>(ProgramTakeoverRules.Default);
            builder.Register<DescentCommands>(Lifetime.Scoped).As<IDescentCommands>();
            builder.Register<ILandingSiteReadouts>(resolver => new LandingSiteReadouts(resolver.Resolve<IBodyCatalog>(), resolver.Resolve<IEphemeris>(),
                resolver.Resolve<IBodyFrames>(), resolver.Resolve<ITerrainModel>(), resolver.Resolve<IUniverseReader>(), resolver.Resolve<IFlightPlanReader>(),
                _flightControl.SiteFootprintRadius), Lifetime.Scoped);

            builder.RegisterInstance(_simulation.ToRailsSettings());
            builder.RegisterInstance(_simulation.ToContactSettings());
            builder.Register<SurfaceHold>(Lifetime.Scoped).As<IVehicleHold>();
            builder.Register<LandingGear>(Lifetime.Scoped).As<ILandingGearReader, ILandingGearCommands>();
            builder.Register<ContactGeometry>(Lifetime.Scoped).As<IContactGeometry>();
            builder.Register<StaticStability>(Lifetime.Scoped).As<IStaticStability>();
            builder.Register<SurfaceReadouts>(Lifetime.Scoped).As<ISurfaceReadouts>();
            builder.Register<SurfaceStay>(Lifetime.Scoped).As<ISurfaceStay>();
            builder.Register<TouchdownReader>(Lifetime.Scoped).As<ITouchdownReader>();
            builder.Register<RailsFloor>(Lifetime.Scoped).As<IRailsFloor>();
            builder.Register<RailsHandoff>(Lifetime.Scoped).As<IRailsHandoff>();
            builder.Register<ReferenceFrameHandoff>(Lifetime.Scoped).As<IReferenceFrameHandoff>();
            builder.Register<PlanWarpSchedule>(Lifetime.Scoped);
            builder.Register<DescentWarpSchedule>(Lifetime.Scoped);
            builder.Register<IWarpEventSchedule>(resolver => new WarpEventSchedules(new IWarpEventSchedule[]
            {
                resolver.Resolve<PlanWarpSchedule>(), resolver.Resolve<DescentWarpSchedule>(),
            }), Lifetime.Scoped);
            builder.Register<RailsPolicy>(Lifetime.Scoped).As<IRailsPolicy>();
            builder.Register<DescentWarpCeiling>(Lifetime.Scoped).As<IWarpCeiling>();
            builder.Register<WarpLimits>(Lifetime.Scoped).As<IWarpLimits>();
            builder.Register<RigidStructuralModel>(Lifetime.Scoped).As<IStructuralModel>();
            builder.Register<StructureReader>(Lifetime.Scoped).As<IStructureReader>();

            builder.Register(
                resolver => new HeightFieldCommitPhase(resolver.Resolve<IHeightFieldRegistry>(), resolver.Resolve<ITerrainModel>(), resolver.Resolve<IBodyFrames>(),
                    resolver.Resolve<IBodyCatalog>(), _simulation.TerrainCommitClearance),
                Lifetime.Scoped);
            builder.Register<NodeBurnRecorder>(Lifetime.Scoped).As<INodeBurnRecorder, ICheckpointRestoreListener>();
            builder.Register<GuidancePhase>(Lifetime.Scoped);
            builder.Register<ControlPhase>(Lifetime.Scoped);
            builder.Register<RailsHandoffPhase>(Lifetime.Scoped);
            builder.Register<PropulsionPhase>(Lifetime.Scoped);
            builder.Register<AerodynamicsPhase>(Lifetime.Scoped);
            builder.Register<ParachutePhase>(Lifetime.Scoped);
            builder.Register<PartLoss>(Lifetime.Scoped).As<IPartLoss>();
            builder.RegisterInstance(ThermalSettings.Default);
            builder.Register<StagnationHeating>(Lifetime.Scoped).As<IStagnationHeating>();
            builder.Register<ThermalPhase>(Lifetime.Scoped);
            builder.Register<GravityPhase>(Lifetime.Scoped);
            builder.Register<ContactPhase>(Lifetime.Scoped);
            builder.Register<StructurePhase>(Lifetime.Scoped);
            builder.Register<IntegrationPhase>(Lifetime.Scoped);
            builder.Register<CoastPhase>(Lifetime.Scoped);
            builder.Register<ReferenceFramePhase>(Lifetime.Scoped);

            // The phase order, written out (rules §11.2). This list is the simulation step.
            builder.Register(
                resolver => new SimulationPhaseOrder(
                    resolver.Resolve<CheckpointPhase>(),
                    resolver.Resolve<HeightFieldCommitPhase>(),
                    resolver.Resolve<GuidancePhase>(),
                    resolver.Resolve<ControlPhase>(),
                    resolver.Resolve<RailsHandoffPhase>(),
                    resolver.Resolve<PropulsionPhase>(),
                    resolver.Resolve<AerodynamicsPhase>(),
                    resolver.Resolve<ParachutePhase>(),
                    resolver.Resolve<GravityPhase>(),
                    resolver.Resolve<ContactPhase>(),
                    resolver.Resolve<StructurePhase>(),
                    resolver.Resolve<IntegrationPhase>(),
                    resolver.Resolve<ThermalPhase>(),
                    resolver.Resolve<CoastPhase>(),
                    resolver.Resolve<ReferenceFramePhase>(),
                    resolver.Resolve<Spatium.Core.Mission.MissionRecorderPhase>()),
                Lifetime.Scoped);

            // Built here, not auto-wired: Core's coordinator takes its phases as a list, which comes from the named order.
            builder.Register<ISimulationCoordinator>(
                resolver => new SimulationCoordinator(
                    resolver.Resolve<UniverseState>(),
                    resolver.Resolve<SimulationPhaseOrder>().Phases,
                    resolver.Resolve<SimulationSettings>(),
                    resolver.Resolve<ISimulationClockDriver>(),
                    resolver.Resolve<IRailsPolicy>(),
                    resolver.Resolve<IWarpLimits>(),
                    resolver.Resolve<ISimulationEventSink>()),
                Lifetime.Scoped);
        }

        void RegisterPresentation(IContainerBuilder builder)
        {
            builder.RegisterComponent(_sky).As<ISkyRenderer, ISkyRendererSetup, IShadowRangeReader>();
            builder.RegisterComponent(_graphicsQualityService).As<IGraphicsQualityService>();
            builder.RegisterComponent(_camera);
            builder.RegisterComponent(_vehicleRoot);
            builder.RegisterComponent(_map);
            builder.RegisterComponent(_launchSite);

            // The Input System adapter, and its keys gated by the UI in one place (a field typing, the flight menu up): every flight,
            // session, camera and planning consumer reads the gated decorator; the pointer is gated per action by the map.
            builder.Register<InputSystemControls>(Lifetime.Scoped).AsSelf().As<IPointerInput>();
            builder.Register(
                resolver =>
                {
                    InputSystemControls controls = resolver.Resolve<InputSystemControls>();
                    return new UiGatedInput(controls, controls, controls, controls, resolver.Resolve<IUiGate>(), resolver.Resolve<IUiKeyboardRelease>(),
                        resolver.Resolve<ITimeProvider>());
                },
                Lifetime.Scoped).As<IFlightInput, ISessionInput, ICameraInput, IPlanningInput>();
            builder.Register<FloatingOrigin>(Lifetime.Scoped).As<IFloatingOrigin, IFloatingOriginControl>();
            builder.Register<SessionGate>(Lifetime.Scoped).As<ISessionGate, ISessionGateControl>();
            builder.Register<SessionCommands>(Lifetime.Scoped).AsSelf().As<ISessionCommands>();

            builder.Register<PartVisualLibrary>(Lifetime.Scoped).AsSelf().As<IPartVisualLibrary>();
            builder.Register<EffectVisualLibrary>(Lifetime.Scoped).AsSelf().As<IEffectVisualLibrary>();
            builder.Register<LaunchFacilitySelection>(Lifetime.Scoped).As<ILaunchFacilitySelection>();
            builder.Register<LaunchSiteViewFactory>(Lifetime.Scoped);
            builder.Register<VehicleViewFactory>(Lifetime.Scoped).As<IVehicleViewFactory>();
            builder.Register<LegPoses>(Lifetime.Scoped).As<ILegPoses>();

            builder.Register<AscentProgramSource>(Lifetime.Scoped).As<IAscentProgramSource>();
            builder.Register<FlightProgramControls>(Lifetime.Scoped);
            builder.Register<FlightControlPresenter>(Lifetime.Scoped).AsSelf().As<IFlightControlState, IFlightCommands, IAutopilot>();
            builder.Register<WarpPresenter>(Lifetime.Scoped).AsSelf().As<IWarpCommands, IWarpLadder>();
            builder.Register<FocusPresenter>(Lifetime.Scoped).AsSelf().As<ICameraFocus, IOriginShift>();
            builder.Register<AtmosphereAirSource>(Lifetime.Scoped).As<IAirFractionSource>();
            builder.Register<VehicleEnvironment>(Lifetime.Scoped).As<IVehicleEnvironment>();
            builder.Register<LaunchSiteFrame>(Lifetime.Scoped).As<ILaunchSiteFrame>();
            builder.Register<LaunchSitePresenter>(Lifetime.Scoped);
            builder.Register<SkyPresenter>(Lifetime.Scoped).AsSelf().As<ISkyPlanet>();
            builder.Register<SunShadowPresenter>(Lifetime.Scoped);
            builder.Register<VehiclesPresenter>(Lifetime.Scoped).AsSelf().As<IVehicleViewReader, IVehicleViewLookup>();
            builder.Register<TerrainStreamingPresenter>(Lifetime.Scoped);
            // The flight camera's views (CHASE → COCKPIT → DOWN) and the cockpit (Sprint 5 T6).
            CockpitInstaller.RegisterCamera(builder);
            CockpitInstaller.Register(builder, _cockpit, _cockpitPanel);
            PlanningInstaller.RegisterPresentation(builder, _planningHud, _mapPlanning);
            HudInstaller.Register(builder, _hudSettings, _hud, _mapOverlay);
            EntryInstaller.Register(builder, _entryHud);
            FlightComputerInstaller.Register(builder, _programHud, _landingHud);
            // The flight menu (Esc): resume, the reverts, exit (vehicle-assembly UX §12).
            builder.RegisterComponent(_flightMenu);
            builder.Register<FlightMenuPresenter>(Lifetime.Scoped).AsSelf().As<IFlightMenu>();
            AudioInstaller.Register(builder, _flightAudioSettings, _audio);
            TerrainInstaller.Register(builder, _terrain);
            ReturnLookInstaller.Register(builder, _entryEffects, _ocean);

            // The presentation order, written out: session keys → warp (and warp to next event) → input (and redesignation) → focus (moves
            // the origin) → sky → the sea (waves and the ocean surface) → vehicles (then afloat on the swell, their splashes, their entry
            // plasma) → the cockpit seat (the eye on the posed capsule) → planning read model → terrain streaming (reads its paths) → map (camera and bodies, then the
            // plan layer: drawing and the site, then the pointer and keys) → camera → the cockpit interior (shown with the view) → the exposure (after every band's say) → the cabin's daylight and plasma light → terrain patches and rocks (read the camera's place) →
            // HUD read models (model, landing model, the site in view, landing alerts, then the alert feed, which ranks them) → the cockpit's instruments → UI (the cockpit's displays and overlay after the HUD's) → audio
            // (last: it reads the alert feed and the camera pose). The camera and the map's site read the landing model a frame old (its
            // heading, radar altitude and site move little in a frame). Input is written this frame and read by
            // the next simulation step.
            builder.Register(
                resolver => new FramePresenterOrder(
                    resolver.Resolve<SessionCommands>(),
                    resolver.Resolve<WarpPresenter>(),
                    resolver.Resolve<WarpToEventPresenter>(),
                    resolver.Resolve<FlightControlPresenter>(),
                    resolver.Resolve<RedesignationPresenter>(),
                    resolver.Resolve<FocusPresenter>(),
                    resolver.Resolve<SkyPresenter>(),
                    resolver.Resolve<SunShadowPresenter>(),
                    resolver.Resolve<FocusSunlight>(),
                    resolver.Resolve<Spatium.Gameplay.Sea.OceanPresenter>(),
                    resolver.Resolve<LaunchSitePresenter>(),
                    resolver.Resolve<VehiclesPresenter>(),
                    resolver.Resolve<Spatium.Gameplay.Sea.FloatingPresenter>(),
                    resolver.Resolve<ParachutesPresenter>(),
                    resolver.Resolve<Spatium.Gameplay.Sea.SplashPresenter>(),
                    resolver.Resolve<CockpitSeat>(),
                    resolver.Resolve<PlanningReadModel>(),
                    resolver.Resolve<ReturnPlanModel>(),
                    resolver.Resolve<TerrainStreamingPresenter>(),
                    resolver.Resolve<MapPresenter>(),
                    resolver.Resolve<MapPlanDrawing>(),
                    resolver.Resolve<MapEntryMarkers>(),
                    resolver.Resolve<MapSiteMarker>(),
                    resolver.Resolve<MapPlanInteraction>(),
                    resolver.Resolve<OrbitCameraPresenter>(),
                    resolver.Resolve<CockpitInteriorPresenter>(),
                    resolver.Resolve<Spatium.Gameplay.Entry.EntryEffectsPresenter>(),
                    resolver.Resolve<ExposureOperator>(),
                    resolver.Resolve<CockpitDaylightPresenter>(),
                    resolver.Resolve<CockpitPlasmaLightPresenter>(),
                    resolver.Resolve<TerrainPresenter>(),
                    resolver.Resolve<RockPresenter>(),
                    resolver.Resolve<FlightHudModel>(),
                    resolver.Resolve<LandingHudModel>(),
                    resolver.Resolve<EntryHudModel>(),
                    resolver.Resolve<MissionSummaryModel>(),
                    resolver.Resolve<SurfaceWindowModel>(),
                    resolver.Resolve<HintFeed>(),
                    resolver.Resolve<WorldSiteMarker>(),
                    resolver.Resolve<LandingAlerts>(),
                    resolver.Resolve<EngageAlerts>(),
                    resolver.Resolve<EntryAlerts>(),
                    resolver.Resolve<VehicleLossAlerts>(),
                    resolver.Resolve<CheckpointAlerts>(),
                    resolver.Resolve<AlertFeed>(),
                    resolver.Resolve<CockpitInstrumentsPresenter>(),
                    resolver.Resolve<FlightHudPresenter>(),
                    resolver.Resolve<OrbitBlockPresenter>(),
                    resolver.Resolve<StageStackPresenter>(),
                    resolver.Resolve<PlanningHudPresenter>(),
                    resolver.Resolve<ProgramHudPresenter>(),
                    resolver.Resolve<LandingHudPresenter>(),
                    resolver.Resolve<EntryHudPresenter>(),
                    resolver.Resolve<MissionSummaryPresenter>(),
                    resolver.Resolve<SurfaceWindowPresenter>(),
                    resolver.Resolve<HintPresenter>(),
                    resolver.Resolve<CockpitDisplaysPresenter>(),
                    resolver.Resolve<CockpitOverlayPresenter>(),
                    resolver.Resolve<MapOverlayPresenter>(),
                    resolver.Resolve<MapHoverCardPresenter>(),
                    resolver.Resolve<MapNodeCardPresenter>(),
                    resolver.Resolve<MapNodeEntryPresenter>(),
                    resolver.Resolve<MapReturnPresenter>(),
                    resolver.Resolve<MapBurnStripPresenter>(),
                    resolver.Resolve<MapSiteCardPresenter>(),
                    resolver.Resolve<FlightMenuPresenter>(),
                    resolver.Resolve<CheckpointMenuPresenter>(),
                    resolver.Resolve<FlightAudioPresenter>(),
                    resolver.Resolve<FlightAudioEvents>()),
                Lifetime.Scoped);
        }

        /// <summary>
        /// The session's startup sequence, written out (rules §3): sky → graphics quality → part art, cockpit interiors and effect art → terrain (the
        /// launch body's height data, before anything stands on it; other bodies stream in when first reached) → launch pad →
        /// vehicle → the active vehicle's reference and target bodies' terrain, awaited and applied before the first step → warm
        /// view pools (vehicles; terrain patches and rocks when the session starts at a body they draw).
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
                    resolver.Resolve<CockpitInteriorLibrary>(),
                    resolver.Resolve<WarmCockpitInteriorsCommand>(),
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
