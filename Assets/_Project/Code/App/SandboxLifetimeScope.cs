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
        [Tooltip("Low, Medium, High: the player's choice picks one (living-vehicle UX §12).")]
        [SerializeField] GraphicsQualityTier[] _graphicsQualityTiers;
        [SerializeField] LaunchFacilityLibraryAsset _launchFacilities;
        [SerializeField] VehicleEffectsAsset _vehicleEffects;
        [SerializeField] TerrainSettings _terrain;
        [SerializeField] CockpitSettings _cockpit;
        [SerializeField] Spatium.Gameplay.Entry.EntryEffectsSettings _entryEffects;
        [SerializeField] Spatium.Gameplay.Sea.OceanSettings _ocean;
        [SerializeField] LaunchLookSettings _launchLook;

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
        [SerializeField] SystemsHudView _systemsHud;
        [SerializeField] CockpitPanelView _cockpitPanel;
        [SerializeField] Spatium.UI.Saves.SaveScreenView _saveScreen;
        [SerializeField] Spatium.UI.Settings.SettingsScreenView _settingsScreen;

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
#if SPATIUM_SMOKE
            SmokeInstaller.RegisterSandbox(builder);
#endif
        }

        void RequireReferences()
        {
            if (_universe == null || _partLibrary == null || _simulation == null || _cameraRig == null || _flightControl == null
                || _mapSettings == null || _planningSettings == null || _planningHud == null || _mapPlanning == null || _scenePresentation == null || _skySettings == null || _graphicsQualityTiers == null || _graphicsQualityTiers.Length != 3 || _launchFacilities == null
                || _vehicleEffects == null || _terrain == null || _graphicsQualityService == null || _sky == null || _camera == null || _vehicleRoot == null || _map == null || _launchSite == null
                || _hudSettings == null || _hud == null || _mapOverlay == null || _flightMenu == null || _programHud == null || _landingHud == null || _flightAudioSettings == null || _audio == null
                || _cockpit == null || _cockpitPanel == null || _saveScreen == null || _settingsScreen == null || _entryHud == null || _systemsHud == null || _entryEffects == null || _ocean == null || _launchLook == null)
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
            // The tier the session starts with: the player's choice (UX §12); a change in flight applies through GraphicsQualityPresenter.
            builder.Register(resolver => resolver.Resolve<GraphicsQualityTiers>().Tier(resolver.Resolve<Spatium.Services.Settings.IUserSettings>().Quality),
                Lifetime.Scoped);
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
            builder.Register<ILaunchSite>(_ => BodyDefinitionMapper.ToLaunchSite(_universe), Lifetime.Scoped);

            builder.Register<KeplerOrbitMath>(Lifetime.Scoped).As<IOrbitMath>();
            builder.Register<KeplerEphemeris>(Lifetime.Scoped).As<IEphemeris>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<PatchedConicsGravityModel>(Lifetime.Scoped).As<IGravityModel>();
            builder.Register<OrbitReader>(Lifetime.Scoped).As<IOrbitReader>();
            // Prediction and planning (Sprint 4 T2), their tunables from the planning asset (one home).
            PlanningInstaller.RegisterSettings(builder, _planningSettings);
            PlanningInstaller.RegisterCore(builder);

            // One installer per feature (S5 T8, review E8); each registers its own step phases, ordered below.
            VehicleInstaller.Register(builder, _flightControl);
            FlightPhysicsInstaller.Register(builder, _simulation);
            ContactInstaller.Register(builder, _simulation);
            FlightProgramInstaller.Register(builder, _flightControl);
            // Sprint 5 T4: ASCENT from a surface, ENTRY, the return planners, the mission record and the checkpoints.
            ReturnInstaller.Register(builder, _flightControl);
            FlightProgramInstaller.RegisterProgramTable(builder);
            // Sprint 6 T4: the living vehicle — power, life support, attitude propellant, comms.
            VehicleSystemsInstaller.Register(builder, _simulation);
            // Sprint 6 T5: flight saves on disk (quicksave, autosaves at the checkpoint moments, load).
            SaveInstaller.Register(builder);

            // The phase order, written out (rules §11.2). This list is the simulation step.
            builder.Register(
                resolver => new SimulationPhaseOrder(
                    resolver.Resolve<CheckpointPhase>(),
                    resolver.Resolve<HeightFieldCommitPhase>(),
                    resolver.Resolve<Spatium.Core.VehicleSystems.VehicleSystemsPhase>(),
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
                    resolver.Resolve<Spatium.Core.Mission.MissionRecorderPhase>(),
                    resolver.Resolve<Spatium.Core.Mission.MissionSystemsRecorderPhase>()),
                Lifetime.Scoped);

            // Built here, not auto-wired: Core's coordinator takes its phases as a list, which comes from the named order.
            builder.Register(
                resolver => new SimulationCoordinator(
                    resolver.Resolve<UniverseState>(),
                    resolver.Resolve<SimulationPhaseOrder>().Phases,
                    resolver.Resolve<SimulationSettings>(),
                    resolver.Resolve<ISimulationClockDriver>(),
                    resolver.Resolve<IRailsPolicy>(),
                    resolver.Resolve<IWarpLimits>(),
                    resolver.Resolve<ISimulationEventSink>()),
                Lifetime.Scoped).As<ISimulationCoordinator, ISimulationCoordinatorCarry>();
        }

        void RegisterPresentation(IContainerBuilder builder)
        {
            builder.RegisterComponent(_sky).As<ISkyRenderer, ISkyRendererSetup, IShadowRangeReader>();
            builder.RegisterComponent(_graphicsQualityService).As<IGraphicsQualityService>();
            builder.RegisterComponent(_camera);
            builder.RegisterComponent(_vehicleRoot);
            builder.RegisterComponent(_map);
            builder.RegisterComponent(_launchSite);
            SessionInstaller.Register(builder);
            // The flight camera's views (CHASE → COCKPIT → DOWN) and the cockpit (Sprint 5 T6).
            CockpitInstaller.RegisterCamera(builder);
            CockpitInstaller.Register(builder, _cockpit, _cockpitPanel);
            PlanningInstaller.RegisterPresentation(builder, _planningHud, _mapPlanning);
            HudInstaller.Register(builder, _hudSettings, _hud, _mapOverlay);
            HudInstaller.RegisterSystems(builder, _systemsHud);
            EntryInstaller.Register(builder, _entryHud);
            FlightComputerInstaller.Register(builder, _programHud, _landingHud);
            // The flight menu (Esc): resume, the reverts, exit (vehicle-assembly UX §12).
            builder.RegisterComponent(_flightMenu);
            builder.Register<FlightMenuPresenter>(Lifetime.Scoped).AsSelf().As<IFlightMenu>();
            // S6 T6b: saves and settings on screen (F5/F9, the save and settings pages, the indicator, the periodic autosave, the settings applied).
            SaveScreenInstaller.RegisterFlight(builder, _saveScreen, _settingsScreen, _graphicsQualityTiers);
            AudioInstaller.Register(builder, _flightAudioSettings, _audio);
            TerrainInstaller.Register(builder, _terrain);
            ReturnLookInstaller.Register(builder, _entryEffects, _ocean);
            LaunchLookInstaller.Register(builder, _launchLook);
            ExposureInstaller.Register(builder);

            // The presentation order, written out: session keys → warp (and warp to next event) → input (and redesignation) → focus (moves
            // the origin) → sky → the Sun at the focus and the light it gives the effects → the sea (waves and the ocean surface) → the
            // launch site and its floodlights → vehicles (then their plumes' light and the pad's steam, afloat on the swell, their
            // splashes, their entry plasma) → the cockpit seat (the eye on the posed capsule) → planning read model → terrain streaming (reads its paths) → map (camera and bodies, then the
            // plan layer: drawing and the site, then the pointer and keys) → camera → the cockpit interior (shown with the view) → the exposure (after every band's say) → the cabin's daylight and plasma light → terrain patches and rocks (read the camera's place) →
            // HUD read models (model, landing model, the site in view, landing alerts, then the alert feed, which ranks them) → the cockpit's instruments → UI (the cockpit's displays and overlay after the HUD's) → audio
            // (last: it reads the alert feed and the camera pose). The camera and the map's site read the landing model a frame old (its
            // heading, radar altitude and site move little in a frame). Input is written this frame and read by
            // the next simulation step.
            builder.Register(
                resolver => new FramePresenterOrder(
                    resolver.Resolve<SessionCommands>(),
                    resolver.Resolve<RevertKeyPresenter>(),
                    resolver.Resolve<Spatium.UI.Saves.SaveKeysPresenter>(),
                    resolver.Resolve<Spatium.UI.Saves.AutosavePresenter>(),
                    resolver.Resolve<AudioVolumePresenter>(),
                    resolver.Resolve<GraphicsQualityPresenter>(),
                    resolver.Resolve<WarpPresenter>(),
                    resolver.Resolve<WarpToEventPresenter>(),
                    resolver.Resolve<FlightControlPresenter>(),
                    resolver.Resolve<RedesignationPresenter>(),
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
                    resolver.Resolve<Spatium.Gameplay.Sea.FloatingPresenter>(),
                    resolver.Resolve<ParachutesPresenter>(),
                    resolver.Resolve<Spatium.Gameplay.Sea.SplashPresenter>(),
                    resolver.Resolve<CockpitSeat>(),
                    resolver.Resolve<PlanningReadModel>(),
                    resolver.Resolve<ReturnPlanModel>(),
                    resolver.Resolve<TerrainStreamingPresenter>(),
                    resolver.Resolve<MapPresenter>(),
                    resolver.Resolve<MapPlanDrawing>(),
                    resolver.Resolve<MapSystemsSpans>(),
                    resolver.Resolve<MapSystemsRails>(),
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
                    resolver.Resolve<SiteVegetationPresenter>(),
                    resolver.Resolve<RockPresenter>(),
                    resolver.Resolve<FlightHudModel>(),
                    resolver.Resolve<LandingHudModel>(),
                    resolver.Resolve<ClearanceModel>(),
                    resolver.Resolve<EntryHudModel>(),
                    resolver.Resolve<SplashMoment>(),
                    resolver.Resolve<SplashCameraCue>(),
                    resolver.Resolve<SystemsReadModel>(),
                    resolver.Resolve<WarpStopReason>(),
                    resolver.Resolve<SystemsPins>(),
                    resolver.Resolve<CrewLostModel>(),
                    resolver.Resolve<SeparationVerdictModel>(),
                    resolver.Resolve<NextEventLineModel>(),
                    resolver.Resolve<MissionSummaryModel>(),
                    resolver.Resolve<MissionSystemsSummary>(),
                    resolver.Resolve<SurfaceWindowModel>(),
                    resolver.Resolve<HintFeed>(),
                    resolver.Resolve<WorldSiteMarker>(),
                    resolver.Resolve<LandingAlerts>(),
                    resolver.Resolve<EngageAlerts>(),
                    resolver.Resolve<EntryAlerts>(),
                    resolver.Resolve<VehicleLossAlerts>(),
                    resolver.Resolve<Spatium.UI.Saves.LoadAdvisoryPresenter>(),
                    resolver.Resolve<SystemsConditionAlerts>(),
                    resolver.Resolve<SystemsEventAlerts>(),
                    resolver.Resolve<AlertFeed>(),
                    resolver.Resolve<CockpitInstrumentsPresenter>(),
                    resolver.Resolve<FlightHudPresenter>(),
                    resolver.Resolve<Spatium.UI.Settings.DisplaySettingsPresenter>(),
                    resolver.Resolve<Spatium.UI.Saves.SaveIndicatorPresenter>(),
                    resolver.Resolve<WarpBlockPresenter>(),
                    resolver.Resolve<SystemsBlockPresenter>(),
                    resolver.Resolve<AlertLinePresenter>(),
                    resolver.Resolve<OrbitBlockPresenter>(),
                    resolver.Resolve<StageStackPresenter>(),
                    resolver.Resolve<PlanningHudPresenter>(),
                    resolver.Resolve<NextEventLinePresenter>(),
                    resolver.Resolve<ProgramHudPresenter>(),
                    resolver.Resolve<LandingHudPresenter>(),
                    resolver.Resolve<ClearancePresenter>(),
                    resolver.Resolve<EntryHudPresenter>(),
                    resolver.Resolve<MissionSummaryPresenter>(),
                    resolver.Resolve<VehicleLostPresenter>(),
                    resolver.Resolve<CrewLostPresenter>(),
                    resolver.Resolve<SplashMomentPresenter>(),
                    resolver.Resolve<SurfaceWindowPresenter>(),
                    resolver.Resolve<PadWindowPresenter>(),
                    resolver.Resolve<HintPresenter>(),
                    resolver.Resolve<CockpitDisplaysPresenter>(),
                    resolver.Resolve<CockpitOverlayPresenter>(),
                    resolver.Resolve<MapOverlayPresenter>(),
                    resolver.Resolve<MapHoverCardPresenter>(),
                    resolver.Resolve<MapNodeCardPresenter>(),
                    resolver.Resolve<MapNodeSystemsPresenter>(),
                    resolver.Resolve<MapRailHoverPresenter>(),
                    resolver.Resolve<MapNodeEntryPresenter>(),
                    resolver.Resolve<MapReturnPresenter>(),
                    resolver.Resolve<MapBurnStripPresenter>(),
                    resolver.Resolve<MapSiteCardPresenter>(),
                    resolver.Resolve<FlightMenuPresenter>(),
                    resolver.Resolve<Spatium.UI.Saves.MenuPagesPresenter>(),
                    resolver.Resolve<Spatium.UI.Saves.ResumeFailurePresenter>(),
                    resolver.Resolve<CheckpointMenuPresenter>(),
                    resolver.Resolve<FlightAudioPresenter>(),
                    resolver.Resolve<FlightAudioEvents>()),
                Lifetime.Scoped);
        }

        /// <summary>
        /// The session's startup sequence, written out (rules §3): sky → graphics quality → part art, cockpit interiors and effect art → terrain (the
        /// launch body's height data, before anything stands on it; other bodies stream in when first reached) → launch pad →
        /// vehicle → a mission flight's target → the saves on disk listed, and a session from a save loads it (S6 T6b) → the active vehicle's reference and target bodies' terrain, awaited and applied before the first step → warm
        /// view pools (vehicles; terrain patches and rocks when the session starts at a body they draw).
        /// </summary>
        static void RegisterStartup(IContainerBuilder builder)
        {
            builder.Register<InitializeSkyCommand>(Lifetime.Scoped);
            builder.Register<ApplyGraphicsQualityCommand>(Lifetime.Scoped);
            builder.Register<LoadTerrainCommand>(Lifetime.Scoped);
            builder.Register<SpawnLaunchVehicleCommand>(Lifetime.Scoped);
            builder.Register<SetMissionTargetCommand>(Lifetime.Scoped);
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
                    resolver.Resolve<SetMissionTargetCommand>(),
                    resolver.Resolve<Spatium.Meta.Saves.RefreshSaveCatalogueCommand>(),
                    resolver.Resolve<ResumeFlightCommand>(),
                    resolver.Resolve<AwaitVehicleTerrainCommand>(),
                    resolver.Resolve<WarmVehicleViewsCommand>(),
                    resolver.Resolve<WarmTerrainViewsCommand>()),
                Lifetime.Scoped);
            builder.Register<SandboxStartCommand>(Lifetime.Scoped).As<ISandboxStartCommand>();
        }
    }
}
