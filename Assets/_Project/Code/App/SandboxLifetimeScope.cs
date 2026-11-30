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
    public sealed class SandboxLifetimeScope : FlightSceneScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            FlightSceneAssets scene = RequireScene();

            FlightSceneInstaller.RegisterData(builder, scene);
            FlightSceneInstaller.RegisterSimulation(builder, scene);
            FlightSceneInstaller.RegisterPresentation(builder, scene);
            RegisterFrameOrder(builder);
            RegisterStartup(builder);

            builder.RegisterEntryPoint<SandboxLoop>();
            builder.RegisterEntryPoint<SandboxSessionController>();
#if SPATIUM_SMOKE
            SmokeInstaller.RegisterSandbox(builder);
#endif
        }

        static void RegisterFrameOrder(IContainerBuilder builder)
        {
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
