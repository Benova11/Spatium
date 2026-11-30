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
    /// What a flight scene's scope holds (S8 T6: the split of <see cref="SandboxLifetimeScope"/> so the Watch scene composes the same flight): the
    /// data assets and the scene's components, written by the scene builders, checked once and handed to
    /// <see cref="FlightSceneInstaller"/> as one argument. The Test Range (<see cref="SandboxLifetimeScope"/>) and the company's watched
    /// flight (<see cref="WatchLifetimeScope"/>) register the same simulation and the same views from it; each writes out its own frame
    /// order, startup list and entry points. The field names are the sandbox scope's own, so its scene is unchanged.
    /// </summary>
    public abstract class FlightSceneScope : LifetimeScope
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

        /// <summary>The scene's references as the installers take them; throws when one is missing.</summary>
        protected FlightSceneAssets RequireScene()
        {
            RequireReferences();
            return new FlightSceneAssets
            {
                Universe = _universe,
                PartLibrary = _partLibrary,
                Simulation = _simulation,
                CameraRig = _cameraRig,
                FlightControl = _flightControl,
                MapSettings = _mapSettings,
                PlanningSettings = _planningSettings,
                ScenePresentation = _scenePresentation,
                SkySettings = _skySettings,
                GraphicsQualityTiers = _graphicsQualityTiers,
                LaunchFacilities = _launchFacilities,
                VehicleEffects = _vehicleEffects,
                Terrain = _terrain,
                Cockpit = _cockpit,
                EntryEffects = _entryEffects,
                Ocean = _ocean,
                LaunchLook = _launchLook,
                Sky = _sky,
                GraphicsQualityService = _graphicsQualityService,
                Camera = _camera,
                VehicleRoot = _vehicleRoot,
                Map = _map,
                LaunchSite = _launchSite,
                HudSettings = _hudSettings,
                Hud = _hud,
                MapOverlay = _mapOverlay,
                FlightMenu = _flightMenu,
                PlanningHud = _planningHud,
                MapPlanning = _mapPlanning,
                ProgramHud = _programHud,
                LandingHud = _landingHud,
                EntryHud = _entryHud,
                SystemsHud = _systemsHud,
                CockpitPanel = _cockpitPanel,
                SaveScreen = _saveScreen,
                SettingsScreen = _settingsScreen,
                FlightAudioSettings = _flightAudioSettings,
                Audio = _audio,
            };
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
                    $"{GetType().Name} is missing references. Run Spatium/Setup/Set up project.");
            }
        }
    }
}
