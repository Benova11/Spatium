using Spatium.App;
using Spatium.EditorTools.Content;
using Spatium.UI.Entry;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Writes the entry screen's scene (UX §12): a camera clearing to the panel colour under a fixed-exposure volume, the
    /// screen's UI document (<c>EntryScreen.uxml</c>) and the scope. Generated artefact: change this builder, not the scene.
    /// </summary>
    public static class EntrySceneBuilder
    {
        public static void Build(string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Entry Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<HDAdditionalCameraData>();
            data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
            data.backgroundColorHDR = new Color(0.016f, 0.02f, 0.027f);

            var volume = new GameObject("Entry Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UniverseContentBuilder.MapVolumeProfilePath);

            var screenObject = new GameObject("Entry Screen");
            var document = screenObject.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(UiContentBuilder.PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiContentBuilder.EntryScreenPath);
            var view = screenObject.AddComponent<EntryScreenView>();
            ContentUtil.Write(view, ("_document", document));

            // S6 T6b: the LOAD… and SETTINGS pages over the screen (living-vehicle UX §11.3, §12).
            var saveScreen = UiContentBuilder.CreatePage<Spatium.UI.Saves.SaveScreenView>("Save Screen", UiContentBuilder.SaveScreenPath, 30);
            var settingsScreen = UiContentBuilder.CreatePage<Spatium.UI.Settings.SettingsScreenView>("Settings Screen", UiContentBuilder.SettingsScreenPath, 31);

            var scope = new GameObject("EntryLifetimeScope").AddComponent<EntryLifetimeScope>();
            ContentUtil.Write(scope, ("_view", view), ("_saveScreen", saveScreen), ("_settingsScreen", settingsScreen));

            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
