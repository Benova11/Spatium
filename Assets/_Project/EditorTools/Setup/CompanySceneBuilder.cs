using Spatium.App;
using Spatium.EditorTools.Content;
using Spatium.UI.Company;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Writes the company scene (S8 T3, T4; year-one UX §2): a camera clearing to the panel colour under the map view's fixed-exposure
    /// volume, the company screens' UI document (<c>Board.uxml</c>) with a passive view a screen, and the scope with the game's own data
    /// assets (the flight side flies what the sandbox flies). No 3D: the Board's map is drawn in the panel, and a watched flight loads
    /// its own scene beside this one. Generated artefact: change this builder, not the scene.
    /// </summary>
    public static class CompanySceneBuilder
    {
        public const string BoardPath = "Assets/_Project/UI/Company/Board.uxml";

        public static void Build(string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Company Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<HDAdditionalCameraData>();
            data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            data.backgroundColorHDR = new Color(0.016f, 0.02f, 0.027f);

            var volume = new GameObject("Company Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UniverseContentBuilder.MapVolumeProfilePath);

            // The scene's own picture as one switch: off while the launch scene is up beside it (S8 T6).
            var backdrop = new GameObject("Company Backdrop").AddComponent<Spatium.Gameplay.Company.Watch.CompanyBackdropView>();
            ContentUtil.WriteList(backdrop, "_objects", new Object[] { cameraObject, volume.gameObject });

            var boardObject = new GameObject("Board");
            var document = boardObject.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(UiContentBuilder.PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(BoardPath)
                ?? throw new System.InvalidOperationException($"{BoardPath} is not imported.");
            var view = boardObject.AddComponent<BoardView>();
            ContentUtil.Write(view, ("_document", document));
            // Jobs, the Record and the design desk live in the Board's document (over its body, under its top bar): more passive views on the same tree.
            var jobs = boardObject.AddComponent<JobsView>();
            ContentUtil.Write(jobs, ("_document", document));
            var record = boardObject.AddComponent<RecordView>();
            ContentUtil.Write(record, ("_document", document));
            var desk = boardObject.AddComponent<DesignDeskView>();
            ContentUtil.Write(desk, ("_document", document));

            var scope = new GameObject("CompanyLifetimeScope").AddComponent<CompanyLifetimeScope>();
            ContentUtil.Write(scope,
                ("_universe", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Bodies.UniverseAsset>(UniverseContentBuilder.UniversePath)),
                ("_partLibrary", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Vehicles.Data.PartLibraryAsset>(VehicleContentBuilder.PartLibraryPath)),
                ("_simulation", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Session.SimulationSettingsAsset>(PresentationContentBuilder.SimulationSettingsPath)),
                ("_planningSettings", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Planning.PlanningSettingsAsset>(PresentationContentBuilder.PlanningSettingsPath)),
                ("_flightControl", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Flight.FlightControlSettings>(VehicleContentBuilder.FlightControlPath)),
                ("_board", view),
                ("_jobs", jobs),
                ("_record", record),
                ("_desk", desk),
                ("_backdrop", backdrop));

            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
