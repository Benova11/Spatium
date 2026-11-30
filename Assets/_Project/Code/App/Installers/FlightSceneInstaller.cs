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

namespace Spatium.App.Installers
{
    /// <summary>A flight scene's data assets and scene components, as one argument (filled by <see cref="FlightSceneScope"/>).</summary>
    public sealed class FlightSceneAssets
    {
        public UniverseAsset Universe;
        public PartLibraryAsset PartLibrary;
        public SimulationSettingsAsset Simulation;
        public CameraRigSettings CameraRig;
        public FlightControlSettings FlightControl;
        public MapSettings MapSettings;
        public PlanningSettingsAsset PlanningSettings;
        public ScenePresentationSettings ScenePresentation;
        public SkySettings SkySettings;
        public GraphicsQualityTier[] GraphicsQualityTiers;
        public LaunchFacilityLibraryAsset LaunchFacilities;
        public VehicleEffectsAsset VehicleEffects;
        public TerrainSettings Terrain;
        public CockpitSettings Cockpit;
        public Spatium.Gameplay.Entry.EntryEffectsSettings EntryEffects;
        public Spatium.Gameplay.Sea.OceanSettings Ocean;
        public LaunchLookSettings LaunchLook;
        public HdrpSkyRenderer Sky;
        public HdrpGraphicsQualityService GraphicsQualityService;
        public CameraView Camera;
        public VehicleRoot VehicleRoot;
        public MapView Map;
        public LaunchSiteView LaunchSite;
        public HudSettings HudSettings;
        public FlightHudView Hud;
        public MapOverlayView MapOverlay;
        public FlightMenuView FlightMenu;
        public PlanningHudView PlanningHud;
        public MapPlanningView MapPlanning;
        public ProgramHudView ProgramHud;
        public LandingHudView LandingHud;
        public EntryHudView EntryHud;
        public SystemsHudView SystemsHud;
        public CockpitPanelView CockpitPanel;
        public Spatium.UI.Saves.SaveScreenView SaveScreen;
        public Spatium.UI.Settings.SettingsScreenView SettingsScreen;
        public FlightAudioSettings FlightAudioSettings;
        public UnityAudioService Audio;
    }

    /// <summary>
    /// The flight scene both the Test Range and the company's watched flight are built from (S8 T6; moved here from
    /// <see cref="SandboxLifetimeScope"/> unchanged): the definitions, the pure simulation with its written-out phase order, and the
    /// presentation's services and views. The frame order, the startup order and the entry points are each scope's own.
    /// </summary>
    static class FlightSceneInstaller
    {
        public static void RegisterData(IContainerBuilder builder, FlightSceneAssets a)
        {
            builder.RegisterInstance(a.Universe);
            builder.RegisterInstance(a.PartLibrary);
            builder.RegisterInstance(a.CameraRig);
            builder.RegisterInstance(a.FlightControl);
            builder.RegisterInstance(a.MapSettings);
            builder.RegisterInstance(a.ScenePresentation);
            builder.RegisterInstance(a.SkySettings);
            // The tier the session starts with: the player's choice (UX §12); a change in flight applies through GraphicsQualityPresenter.
            builder.Register(resolver => resolver.Resolve<GraphicsQualityTiers>().Tier(resolver.Resolve<Spatium.Services.Settings.IUserSettings>().Quality),
                Lifetime.Scoped);
            builder.RegisterInstance(a.LaunchFacilities);
            builder.RegisterInstance(a.VehicleEffects);

            // Definitions cross into Core as plain records, built once by the mappers (rules §9).
            builder.Register<IBodyCatalog>(_ => BodyDefinitionMapper.ToCatalog(a.Universe), Lifetime.Scoped);
            builder.Register<IPartCatalog>(_ => VehicleDefinitionMapper.ToCatalog(a.PartLibrary), Lifetime.Scoped);
            builder.Register<BodyPresentationCatalog>(Lifetime.Scoped).As<IBodyPresentationCatalog>();
            builder.Register<SolarSystem>(Lifetime.Scoped).As<ISolarSystem>();
        }

        public static void RegisterSimulation(IContainerBuilder builder, FlightSceneAssets a)
        {
            // The simulation's tunables come from their asset (rules §9), mapped into Core's records once.
            builder.RegisterInstance(a.Simulation.ToSimulationSettings());
            builder.Register(_ =>
            {
                var state = new UniverseState { Seed = 1 };
                state.Restore(a.Universe.StartTime, 0, 0);
                return state;
            }, Lifetime.Scoped);
            builder.Register<UniverseReader>(Lifetime.Scoped).As<IUniverseReader>();
            builder.Register<SimulationClock>(Lifetime.Scoped).As<ISimulationClock, ISimulationClockControl, ISimulationClockDriver>();
            builder.Register<MessagePipeSimulationEvents>(Lifetime.Scoped).As<ISimulationEventSink, ISimulationEventQueue>();
            builder.Register<ILaunchSite>(_ => BodyDefinitionMapper.ToLaunchSite(a.Universe), Lifetime.Scoped);

            builder.Register<KeplerOrbitMath>(Lifetime.Scoped).As<IOrbitMath>();
            builder.Register<KeplerEphemeris>(Lifetime.Scoped).As<IEphemeris>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<PatchedConicsGravityModel>(Lifetime.Scoped).As<IGravityModel>();
            builder.Register<OrbitReader>(Lifetime.Scoped).As<IOrbitReader>();
            // Prediction and planning (Sprint 4 T2), their tunables from the planning asset (one home).
            PlanningInstaller.RegisterSettings(builder, a.PlanningSettings);
            PlanningInstaller.RegisterCore(builder);

            // One installer per feature (S5 T8, review E8); each registers its own step phases, ordered below.
            VehicleInstaller.Register(builder, a.FlightControl);
            FlightPhysicsInstaller.Register(builder, a.Simulation);
            ContactInstaller.Register(builder, a.Simulation);
            FlightProgramInstaller.Register(builder, a.FlightControl);
            // Sprint 5 T4: ASCENT from a surface, ENTRY, the return planners, the mission record and the checkpoints.
            ReturnInstaller.Register(builder, a.FlightControl);
            FlightProgramInstaller.RegisterProgramTable(builder);
            // Sprint 6 T4: the living vehicle — power, life support, attitude propellant, comms.
            VehicleSystemsInstaller.Register(builder, a.Simulation);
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

        public static void RegisterPresentation(IContainerBuilder builder, FlightSceneAssets a)
        {
            builder.RegisterComponent(a.Sky).As<ISkyRenderer, ISkyRendererSetup, IShadowRangeReader>();
            builder.RegisterComponent(a.GraphicsQualityService).As<IGraphicsQualityService>();
            builder.RegisterComponent(a.Camera);
            builder.RegisterComponent(a.VehicleRoot);
            builder.RegisterComponent(a.Map);
            builder.RegisterComponent(a.LaunchSite);
            SessionInstaller.Register(builder);
            // The flight camera's views (CHASE → COCKPIT → DOWN) and the cockpit (Sprint 5 T6).
            CockpitInstaller.RegisterCamera(builder);
            CockpitInstaller.Register(builder, a.Cockpit, a.CockpitPanel);
            PlanningInstaller.RegisterPresentation(builder, a.PlanningHud, a.MapPlanning);
            HudInstaller.Register(builder, a.HudSettings, a.Hud, a.MapOverlay);
            HudInstaller.RegisterSystems(builder, a.SystemsHud);
            EntryInstaller.Register(builder, a.EntryHud);
            FlightComputerInstaller.Register(builder, a.ProgramHud, a.LandingHud);
            // The flight menu (Esc): resume, the reverts, exit (vehicle-assembly UX §12).
            builder.RegisterComponent(a.FlightMenu);
            builder.Register<FlightMenuPresenter>(Lifetime.Scoped).AsSelf().As<IFlightMenu>();
            // S6 T6b: saves and settings on screen (F5/F9, the save and settings pages, the indicator, the periodic autosave, the settings applied).
            SaveScreenInstaller.RegisterFlight(builder, a.SaveScreen, a.SettingsScreen, a.GraphicsQualityTiers);
            AudioInstaller.Register(builder, a.FlightAudioSettings, a.Audio);
            TerrainInstaller.Register(builder, a.Terrain);
            ReturnLookInstaller.Register(builder, a.EntryEffects, a.Ocean);
            LaunchLookInstaller.Register(builder, a.LaunchLook);
            ExposureInstaller.Register(builder);
        }
    }
}
