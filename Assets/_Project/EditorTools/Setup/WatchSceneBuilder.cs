using Spatium.App;
using Spatium.EditorTools.Content;
using Spatium.UI.Company;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Writes the Watch scene (S8 T6; year-one UX §5): the launch scene a company flight is watched in, loaded beside the company
    /// scene. It is the sandbox scene's objects (<see cref="SandboxSceneBuilder.Populate{TScope}"/>) under <see cref="WatchLifetimeScope"/>,
    /// with the Test Range's own screens switched off — they are registered with the rest and never presented — and the Watch screen's
    /// document (<c>Watch.uxml</c>: the pad's panel at dawn, the webcast strip, the result card) on the HUD's panel. Generated artefact:
    /// change this builder, not the scene.
    /// </summary>
    public static class WatchSceneBuilder
    {
        public const string WatchPath = "Assets/_Project/UI/Company/Watch.uxml";

        /// <summary>Over the Board's document (order 0) while both scenes are loaded.</summary>
        const int WatchSortingOrder = 40;

        public static void Build(string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WatchLifetimeScope scope = SandboxSceneBuilder.Populate<WatchLifetimeScope>("WatchLifetimeScope", out GameObject[] screens);
            foreach (GameObject screen in screens)
            {
                screen.SetActive(false);
            }

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(WatchPath) == null)
            {
                throw new System.InvalidOperationException($"{WatchPath} is not imported.");
            }

            WatchView watch = UiContentBuilder.CreatePage<WatchView>("Watch", WatchPath, WatchSortingOrder);
            ContentUtil.Write(scope, ("_watch", watch));
            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
