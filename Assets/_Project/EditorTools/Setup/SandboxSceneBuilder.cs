using Spatium.App;
using Spatium.EditorTools.Content;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Gameplay.Hud;
using Spatium.Services.Rendering;
using Spatium.UI.Cockpit;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Writes the sandbox scene from scratch: the scope and every scene object it references. The scene is a
    /// generated artefact — change this builder, not the scene by hand.
    /// </summary>
    public static class SandboxSceneBuilder
    {
        public static void Build(string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Populate<SandboxLifetimeScope>("SandboxLifetimeScope", out _);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        /// <summary>
        /// Fills the open scene with a flight scene's objects and its scope (S8 T6: the Test Range's scene and the company's Watch scene
        /// are the same objects under two scopes of one base, <see cref="FlightSceneScope"/>). <paramref name="screens"/> are the Test
        /// Range's own screens — the HUD, the map and its overlay, the menus, the cockpit's displays — which the Watch scene keeps switched off.
        /// </summary>
        public static TScope Populate<TScope>(string scopeName, out GameObject[] screens) where TScope : FlightSceneScope
        {
            Light sun = CreateSun();
            Light companion = CreateCompanion(sun);
            Light bounce = CreateGroundBounce();

            var skyObject = new GameObject("Sky");
            var volume = skyObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UniverseContentBuilder.SkyVolumeProfilePath);
            var sky = skyObject.AddComponent<HdrpSkyRenderer>();
            var staticSky = skyObject.AddComponent<StaticLightingSky>();
            staticSky.profile = volume.sharedProfile;
            staticSky.staticLightingSkyUniqueID = (int)SkyType.PhysicallyBased;
            ContentUtil.Write(sky, ("_volume", volume), ("_sun", sun), ("_companion", companion), ("_groundBounce", bounce), ("_staticLightingSky", staticSky));
            var quality = skyObject.AddComponent<HdrpGraphicsQualityService>();
            ContentUtil.Write(quality, ("_volume", volume), ("_sun", sun), ("_sky", sky));

            var cameraObject = new GameObject("Flight Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<HDAdditionalCameraData>();
            cameraObject.AddComponent<AudioListener>();
            var cameraView = cameraObject.AddComponent<CameraView>();
            ContentUtil.Write(cameraView, ("_camera", camera));

            var vehicleRoot = new GameObject("Vehicles").AddComponent<VehicleRoot>();
            // The pad is built at session start from its addresses (LaunchSiteViewFactory), not placed in the scene.
            var launchSite = new GameObject("Launch Site").AddComponent<Spatium.Gameplay.Sites.LaunchSiteView>();

            int mapLayer = LayerMask.NameToLayer(MapLayerName);
            skyObject.layer = 0;
            camera.cullingMask = ~(1 << mapLayer);
            cameraObject.GetComponent<HDAdditionalCameraData>().volumeLayerMask = 1 << 0;
            // SMAA (S6 T10): edges and the towers' lattices antialiased within the frame itself — a paused frame or a screenshot is one
            // frame, so a temporal method would leave them as raw as no antialiasing at all.
            HDAdditionalCameraData flightData = cameraObject.GetComponent<HDAdditionalCameraData>();
            flightData.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            flightData.SMAAQuality = HDAdditionalCameraData.SMAAQualityLevel.High;
            MapView map = CreateMap(mapLayer);
            (FlightHudView hud, MapOverlayView mapOverlay) = CreateHud();
            PlanningHudView planningHud = hud.gameObject.AddComponent<PlanningHudView>();
            ContentUtil.Write(planningHud, ("_document", hud.GetComponent<UIDocument>()));
            MapPlanningView mapPlanning = mapOverlay.gameObject.AddComponent<MapPlanningView>();
            ContentUtil.Write(mapPlanning, ("_document", mapOverlay.GetComponent<UIDocument>()));
            ProgramHudView programHud = hud.gameObject.AddComponent<ProgramHudView>();
            ContentUtil.Write(programHud, ("_document", hud.GetComponent<UIDocument>()));
            LandingHudView landingHud = hud.gameObject.AddComponent<LandingHudView>();
            ContentUtil.Write(landingHud, ("_document", hud.GetComponent<UIDocument>()));
            EntryHudView entryHud = hud.gameObject.AddComponent<EntryHudView>();
            ContentUtil.Write(entryHud, ("_document", hud.GetComponent<UIDocument>()));
            SystemsHudView systemsHud = hud.gameObject.AddComponent<SystemsHudView>();
            ContentUtil.Write(systemsHud, ("_document", hud.GetComponent<UIDocument>()));
            FlightMenuView flightMenu = CreateFlightMenu();
            var saveScreen = UiContentBuilder.CreatePage<Spatium.UI.Saves.SaveScreenView>("Save Screen", UiContentBuilder.SaveScreenPath, 30);
            var settingsScreen = UiContentBuilder.CreatePage<Spatium.UI.Settings.SettingsScreenView>("Settings Screen", UiContentBuilder.SettingsScreenPath, 31);
            CockpitPanelView cockpitPanel = CreateCockpitPanel();

            var audio = new GameObject("Audio").AddComponent<Spatium.Services.Audio.UnityAudioService>();

            TScope scope = new GameObject(scopeName).AddComponent<TScope>();
            ContentUtil.Write(scope,
                ("_universe", AssetDatabase.LoadAssetAtPath<UniverseAsset>(UniverseContentBuilder.UniversePath)),
                ("_partLibrary", AssetDatabase.LoadAssetAtPath<PartLibraryAsset>(VehicleContentBuilder.PartLibraryPath)),
                ("_simulation", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Session.SimulationSettingsAsset>(PresentationContentBuilder.SimulationSettingsPath)),
                ("_scenePresentation", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Space.ScenePresentationSettings>(PresentationContentBuilder.ScenePresentationPath)),
                ("_skySettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Sky.SkySettings>(PresentationContentBuilder.SkySettingsPath)),
                ("_launchFacilities", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Sites.LaunchFacilityLibraryAsset>(ArtImportBuilder.LaunchFacilitiesPath)),
                ("_vehicleEffects", AssetDatabase.LoadAssetAtPath<VehicleEffectsAsset>(ArtImportBuilder.VehicleEffectsPath)),
                ("_terrain", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Terrain.TerrainSettings>(PresentationContentBuilder.TerrainSettingsPath)),
                ("_graphicsQualityService", quality),
                ("_cameraRig", AssetDatabase.LoadAssetAtPath<CameraRigSettings>(VehicleContentBuilder.CameraRigPath)),
                ("_flightControl", AssetDatabase.LoadAssetAtPath<FlightControlSettings>(VehicleContentBuilder.FlightControlPath)),
                ("_mapSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Map.MapSettings>(VehicleContentBuilder.MapSettingsPath)),
                ("_planningSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Planning.PlanningSettingsAsset>(PresentationContentBuilder.PlanningSettingsPath)),
                ("_planningHud", planningHud), ("_mapPlanning", mapPlanning), ("_programHud", programHud), ("_landingHud", landingHud), ("_entryHud", entryHud), ("_systemsHud", systemsHud),
                ("_sky", sky), ("_camera", cameraView), ("_vehicleRoot", vehicleRoot), ("_map", map), ("_launchSite", launchSite),
                ("_hudSettings", AssetDatabase.LoadAssetAtPath<HudSettings>(UiContentBuilder.HudSettingsPath)),
                ("_hud", hud), ("_mapOverlay", mapOverlay), ("_flightMenu", flightMenu), ("_saveScreen", saveScreen), ("_settingsScreen", settingsScreen),
                ("_cockpit", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Cockpit.CockpitSettings>(CockpitContentBuilder.SettingsPath)),
                ("_cockpitPanel", cockpitPanel),
                ("_entryEffects", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Entry.EntryEffectsSettings>(EntryLookContentBuilder.EntrySettingsPath)),
                ("_ocean", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Sea.OceanSettings>(EntryLookContentBuilder.OceanSettingsPath)),
                ("_launchLook", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Sites.LaunchLookSettings>(LaunchSiteContentBuilder.SettingsPath)),
                ("_flightAudioSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Audio.FlightAudioSettings>(AudioContentBuilder.FlightAudioSettingsPath)),
                ("_audio", audio));

            var tiers = new Object[PresentationContentBuilder.GraphicsQualityPaths.Length];
            for (int i = 0; i < tiers.Length; i++)
            {
                tiers[i] = AssetDatabase.LoadAssetAtPath<GraphicsQualityTier>(PresentationContentBuilder.GraphicsQualityPaths[i]);
            }

            ContentUtil.WriteList(scope, "_graphicsQualityTiers", tiers);
            screens = new[]
            {
                hud.gameObject, mapOverlay.gameObject, flightMenu.gameObject, saveScreen.gameObject, settingsScreen.gameObject, cockpitPanel.gameObject, map.gameObject,
            };
            return scope;
        }

        public const string MapLayerName = "Map";

        /// <summary>The HUD and the map overlay: two UI documents on one panel, the HUD drawn over the overlay.</summary>
        static (FlightHudView, MapOverlayView) CreateHud()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(UiContentBuilder.PanelSettingsPath);

            var overlayObject = new GameObject("Map Overlay");
            var overlayDocument = overlayObject.AddComponent<UIDocument>();
            overlayDocument.panelSettings = panel;
            overlayDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiContentBuilder.MapOverlayPath);
            overlayDocument.sortingOrder = 0;
            var overlay = overlayObject.AddComponent<MapOverlayView>();
            ContentUtil.Write(overlay, ("_document", overlayDocument));

            var hudObject = new GameObject("Flight HUD");
            var hudDocument = hudObject.AddComponent<UIDocument>();
            hudDocument.panelSettings = panel;
            hudDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiContentBuilder.FlightHudPath);
            hudDocument.sortingOrder = 10;
            var hud = hudObject.AddComponent<FlightHudView>();
            ContentUtil.Write(hud, ("_document", hudDocument));
            return (hud, overlay);
        }

        /// <summary>The flight menu (Esc): its own document on the HUD's panel, drawn over the HUD.</summary>
        static FlightMenuView CreateFlightMenu()
        {
            var menuObject = new GameObject("Flight Menu");
            var document = menuObject.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(UiContentBuilder.PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiContentBuilder.FlightMenuPath);
            document.sortingOrder = 20;
            var menu = menuObject.AddComponent<FlightMenuView>();
            ContentUtil.Write(menu, ("_document", document));
            return menu;
        }

        /// <summary>
        /// The cockpit's display panels (return UX §11.2): one document per display, each on its own panel settings rendering into the
        /// RenderTexture the interior's display quad shows (CockpitContentBuilder), so they never draw on the screen.
        /// </summary>
        static CockpitPanelView CreateCockpitPanel()
        {
            var panelObject = new GameObject("Cockpit Displays");
            var documents = new UIDocument[CockpitContentBuilder.Displays.Length];
            for (int i = 0; i < documents.Length; i++)
            {
                var child = new GameObject(CockpitContentBuilder.Displays[i].Marker);
                child.transform.SetParent(panelObject.transform, false);
                UIDocument document = child.AddComponent<UIDocument>();
                document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(CockpitContentBuilder.PanelSettingsPath(i));
                document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(CockpitContentBuilder.Displays[i].Uxml);
                documents[i] = document;
            }

            var view = panelObject.AddComponent<CockpitPanelView>();
            ContentUtil.Write(view, ("_left", documents[0]), ("_centre", documents[1]), ("_right", documents[2]), ("_timer", documents[3]));
            return view;
        }

        static MapView CreateMap(int layer)
        {
            var mapObject = new GameObject("Map") { layer = layer };
            var root = new GameObject("Map Root") { layer = layer };
            root.transform.SetParent(mapObject.transform, false);

            var cameraObject = new GameObject("Map Camera") { layer = layer };
            cameraObject.transform.SetParent(mapObject.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.cullingMask = 1 << layer;
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 5000f;
            camera.enabled = false;
            var data = cameraObject.AddComponent<HDAdditionalCameraData>();
            data.volumeLayerMask = 1 << layer;
            data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            data.backgroundColorHDR = new Color(0.012f, 0.016f, 0.022f);

            var volumeObject = new GameObject("Map Volume") { layer = layer };
            volumeObject.transform.SetParent(mapObject.transform, false);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UniverseContentBuilder.MapVolumeProfilePath);

            var view = mapObject.AddComponent<MapView>();
            ContentUtil.Write(view,
                ("_camera", camera), ("_root", root.transform),
                ("_sphere", Resources.GetBuiltinResource<Mesh>("Sphere.fbx")),
                ("_bodyMaterial", AssetDatabase.LoadAssetAtPath<Material>(UniverseContentBuilder.MapBodyMaterialPath)),
                ("_lineMaterial", AssetDatabase.LoadAssetAtPath<Material>(UniverseContentBuilder.MapLineMaterialPath)),
                ("_patternLineMaterial", AssetDatabase.LoadAssetAtPath<Material>(UniverseContentBuilder.MapPatternLineMaterialPath)),
                ("_longDash", AssetDatabase.LoadAssetAtPath<Texture2D>(UniverseContentBuilder.MapLongDashPath)),
                ("_shortDash", AssetDatabase.LoadAssetAtPath<Texture2D>(UniverseContentBuilder.MapShortDashPath)),
                ("_dots", AssetDatabase.LoadAssetAtPath<Texture2D>(UniverseContentBuilder.MapDotsPath)),
                ("_layer", layer));
            return view;
        }

        static Light CreateSun()
        {
            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            var data = go.AddComponent<HDAdditionalLightData>();
            // Initialise the way the editor does: a bare component has no shadow resolution and odd defaults.
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            light.type = LightType.Directional;
            light.lightUnit = LightUnit.Lux;
            // Its illuminance is set at run time from the sky settings (SkyPresenter → ISkyRenderer.SetSunIlluminance), its one home.
            light.colorTemperature = 5778f;
            light.useColorTemperature = true;
            // Shadow resolution and distance are the graphics quality tier's (IGraphicsQualityService, at session start).
            data.EnableShadows(true);
            data.interactsWithSky = true;
            data.angularDiameter = 0.533f;
            return light;
        }

        /// <summary>The sunlit ground's light into shadows (airless bodies): shadowless, off the sky, driven by the sky adapter.</summary>
        static Light CreateGroundBounce()
        {
            var go = new GameObject("Ground Bounce");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            var data = go.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            light.type = LightType.Directional;
            light.lightUnit = LightUnit.Lux;
            light.intensity = 0f;
            light.color = new Color(1f, 0.96f, 0.9f);
            data.EnableShadows(false);
            data.interactsWithSky = false;
            light.enabled = false;
            return light;
        }

        static Light CreateCompanion(Light sun)
        {
            var go = new GameObject("Companion Body");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            var data = go.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            light.type = LightType.Directional;
            light.lightUnit = LightUnit.Lux;
            light.intensity = 0.25f; // full-moon illuminance, lux
            data.EnableShadows(false);
            // The sky shader draws the companion with its own maps (ADR-0021, Sprint 4 T7); this light only lights objects.
            data.interactsWithSky = false;
            data.celestialBodyShadingSource = HDAdditionalLightData.CelestialBodyShadingSource.ReflectSunLight;
            data.sunLightOverride = sun;
            data.angularDiameter = 0.52f;
            data.surfaceTint = new Color(0.55f, 0.55f, 0.53f);
            return light;
        }
    }
}
