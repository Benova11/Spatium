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

            Light sun = CreateSun();
            Light companion = CreateCompanion(sun);

            var skyObject = new GameObject("Sky");
            var volume = skyObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UniverseContentBuilder.SkyVolumeProfilePath);
            var sky = skyObject.AddComponent<HdrpSkyRenderer>();
            var staticSky = skyObject.AddComponent<StaticLightingSky>();
            staticSky.profile = volume.sharedProfile;
            staticSky.staticLightingSkyUniqueID = (int)SkyType.PhysicallyBased;
            ContentUtil.Write(sky, ("_volume", volume), ("_sun", sun), ("_companion", companion), ("_staticLightingSky", staticSky));

            var cameraObject = new GameObject("Flight Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<HDAdditionalCameraData>();
            cameraObject.AddComponent<AudioListener>();
            var cameraView = cameraObject.AddComponent<CameraView>();
            ContentUtil.Write(cameraView, ("_camera", camera));

            var vehicleRoot = new GameObject("Vehicles").AddComponent<VehicleRoot>();
            ContentUtil.Write(vehicleRoot, ("_exhaustTrailPrefab", AssetDatabase.LoadAssetAtPath<ExhaustTrailView>(ArtImportBuilder.ExhaustTrailPath)));

            var launchSite = new GameObject("Launch Site").AddComponent<Spatium.Gameplay.Sites.LaunchSiteView>();
            PlaceFacilities(launchSite.transform);

            int mapLayer = LayerMask.NameToLayer(MapLayerName);
            skyObject.layer = 0;
            camera.cullingMask = ~(1 << mapLayer);
            cameraObject.GetComponent<HDAdditionalCameraData>().volumeLayerMask = 1 << 0;
            MapView map = CreateMap(mapLayer);
            (FlightHudView hud, MapOverlayView mapOverlay) = CreateHud();

            var audio = new GameObject("Audio").AddComponent<Spatium.Services.Audio.UnityAudioService>();

            var scope = new GameObject("SandboxLifetimeScope").AddComponent<SandboxLifetimeScope>();
            ContentUtil.Write(scope,
                ("_universe", AssetDatabase.LoadAssetAtPath<UniverseAsset>(UniverseContentBuilder.UniversePath)),
                ("_partLibrary", AssetDatabase.LoadAssetAtPath<PartLibraryAsset>(VehicleContentBuilder.PartLibraryPath)),
                ("_launchVehicle", AssetDatabase.LoadAssetAtPath<VehicleBlueprintAsset>(VehicleContentBuilder.LaunchVehiclePath)),
                ("_simulation", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Session.SimulationSettingsAsset>(PresentationContentBuilder.SimulationSettingsPath)),
                ("_scenePresentation", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Space.ScenePresentationSettings>(PresentationContentBuilder.ScenePresentationPath)),
                ("_skySettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Sky.SkySettings>(PresentationContentBuilder.SkySettingsPath)),
                ("_cameraRig", AssetDatabase.LoadAssetAtPath<CameraRigSettings>(VehicleContentBuilder.CameraRigPath)),
                ("_flightControl", AssetDatabase.LoadAssetAtPath<FlightControlSettings>(VehicleContentBuilder.FlightControlPath)),
                ("_mapSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Map.MapSettings>(VehicleContentBuilder.MapSettingsPath)),
                ("_sky", sky), ("_camera", cameraView), ("_vehicleRoot", vehicleRoot), ("_map", map), ("_launchSite", launchSite),
                ("_hudSettings", AssetDatabase.LoadAssetAtPath<HudSettings>(UiContentBuilder.HudSettingsPath)),
                ("_hud", hud), ("_mapOverlay", mapOverlay),
                ("_flightAudioSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Audio.FlightAudioSettings>(AudioContentBuilder.FlightAudioSettingsPath)),
                ("_audio", audio));

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        public const string MapLayerName = "Map";

        /// <summary>Height of the pad's vehicle plane (the mount's <c>node_vehicle</c>) above the facility origin, metres.</summary>
        const float PadVehiclePlaneHeight = 7.05f;

        /// <summary>
        /// The facility pieces share one pad frame (origin on the ground under the vehicle axis). The launch site
        /// view sits where the vehicle's lowest point rests, so the pad is lowered until the launch vehicle's
        /// bottom stack plane lands on the mount's vehicle plane.
        /// </summary>
        static void PlaceFacilities(Transform site)
        {
            var vehicle = AssetDatabase.LoadAssetAtPath<VehicleBlueprintAsset>(VehicleContentBuilder.LaunchVehiclePath);
            double lowest = double.MaxValue, mountBottom = double.MaxValue;
            foreach (VehicleBlueprintAsset.Placement placement in vehicle.Parts)
            {
                double bottom = placement.z - placement.part.Length * 0.5;
                lowest = System.Math.Min(lowest, bottom);
                if (placement.part.Category != "engine")
                {
                    mountBottom = System.Math.Min(mountBottom, bottom);
                }
            }

            float padHeight = (float)(mountBottom - lowest) - PadVehiclePlaneHeight;
            foreach (string id in new[] { "pad_apron", "pad_mount", "pad_tower" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImportBuilder.PrefabPath("Facilities", id));
                if (prefab == null)
                {
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, site);
                instance.transform.localPosition = new Vector3(0f, padHeight, 0f);
            }
        }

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
            light.intensity = 128000f; // solar illuminance above the atmosphere at 1 AU, lux
            light.colorTemperature = 5778f;
            light.useColorTemperature = true;
            data.EnableShadows(true);
            data.SetShadowResolutionOverride(true);
            data.SetShadowResolution(4096);
            data.interactsWithSky = true;
            data.angularDiameter = 0.533f;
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
            data.interactsWithSky = true;
            data.celestialBodyShadingSource = HDAdditionalLightData.CelestialBodyShadingSource.ReflectSunLight;
            data.sunLightOverride = sun;
            data.angularDiameter = 0.52f;
            data.surfaceTint = new Color(0.55f, 0.55f, 0.53f);
            return light;
        }
    }
}
