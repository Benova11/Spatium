using System.IO;
using System.Reflection;
using Spatium.App;
using Spatium.Gameplay.Flow;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Idempotent project scaffold: config assets, the root scope prefab wired into
    /// <c>VContainerSettings</c>, the Boot and Sandbox scenes, Addressables, HDRP and the desktop player
    /// settings. Safe to re-run; it only creates what is missing and re-asserts the settings.
    /// Headless: <c>Unity -batchmode -quit -executeMethod Spatium.EditorTools.Setup.SpatiumProjectSetup.Run</c>.
    /// </summary>
    public static class SpatiumProjectSetup
    {
        const string Root = "Assets/_Project";
        const string ConfigPath = Root + "/ScriptableObjects/GameFlowConfig.asset";
        const string RootScopePath = Root + "/Prefabs/RootLifetimeScope.prefab";
        const string VContainerSettingsPath = Root + "/Settings/VContainerSettings.asset";
        const string HdrpAssetPath = Root + "/Settings/SpatiumHDRP.asset";
        const string BootScenePath = Root + "/Scenes/Boot.unity";
        const string SandboxScenePath = Root + "/Scenes/Sandbox.unity";
        const string EntryScenePath = Root + "/Scenes/Entry.unity";
        const string AssemblyScenePath = Root + "/Scenes/Assembly.unity";
        const string CompanyScenePath = Root + "/Scenes/Company.unity";
        const string WatchScenePath = Root + "/Scenes/Watch.unity";

        [MenuItem("Spatium/Setup/Set up project")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[SpatiumProjectSetup] Cancelled — open scenes were left untouched.");
                return;
            }

            var config = EnsureAsset<GameFlowConfig>(ConfigPath);
            var rootScope = EnsureRootScopePrefab(config);
            EnsureVContainerSettings(rootScope);
            EnsureHdrp();
            EnsureScenes();
            Content.FlowContentBuilder.Build(config);
            EnsureAddressables(config);
            ApplyPlayerSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpatiumProjectSetup] Project set up.");
        }

        /// <summary>
        /// The company scene alone (S8 T3): written from its builder and made addressable, nothing else regenerated. Headless:
        /// <c>-executeMethod Spatium.EditorTools.Setup.SpatiumProjectSetup.BuildCompanyScene</c>.
        /// </summary>
        [MenuItem("Spatium/Setup/Build company scene")]
        public static void BuildCompanyScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var config = EnsureAsset<GameFlowConfig>(ConfigPath);
            CompanySceneBuilder.Build(CompanyScenePath);
            EnsureAddressables(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpatiumProjectSetup] Company scene built.");
        }

        /// <summary>
        /// The Watch scene and the company scene that opens it (S8 T6): written from their builders and made addressable, nothing else
        /// regenerated. Headless: <c>-executeMethod Spatium.EditorTools.Setup.SpatiumProjectSetup.BuildWatchScene</c>.
        /// </summary>
        [MenuItem("Spatium/Setup/Build watch scene")]
        public static void BuildWatchScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var config = EnsureAsset<GameFlowConfig>(ConfigPath);
            WatchSceneBuilder.Build(WatchScenePath);
            CompanySceneBuilder.Build(CompanyScenePath);
            EnsureAddressables(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpatiumProjectSetup] Watch and company scenes built.");
        }

        static SerializedProperty Property(SerializedObject owner, string name)
        {
            return owner.FindProperty(name) ?? throw new System.InvalidOperationException(
                $"{owner.targetObject.GetType().Name} has no serialized field '{name}'. Was it renamed? Update {nameof(SpatiumProjectSetup)}.");
        }

        static T EnsureAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static RootLifetimeScope EnsureRootScopePrefab(GameFlowConfig config)
        {
            var existing = AssetDatabase.LoadAssetAtPath<RootLifetimeScope>(RootScopePath);
            if (existing == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RootScopePath)!);
                var go = new GameObject("RootLifetimeScope");
                go.AddComponent<RootLifetimeScope>();
                existing = PrefabUtility.SaveAsPrefabAsset(go, RootScopePath).GetComponent<RootLifetimeScope>();
                Object.DestroyImmediate(go);
            }

            var so = new SerializedObject(existing);
            Property(so, "_gameFlowConfig").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existing.gameObject);
            return existing;
        }

        static void EnsureVContainerSettings(RootLifetimeScope rootScope)
        {
            var settings = EnsureAsset<VContainerSettings>(VContainerSettingsPath);
            var so = new SerializedObject(settings);
            Property(so, "RootLifetimeScope").objectReferenceValue = rootScope;
            so.ApplyModifiedPropertiesWithoutUndo();

            var preloaded = new System.Collections.Generic.List<Object>(PlayerSettings.GetPreloadedAssets());
            preloaded.RemoveAll(o => o == null);
            if (!preloaded.Contains(settings))
            {
                preloaded.Add(settings);
                PlayerSettings.SetPreloadedAssets(preloaded.ToArray());
            }
        }

        static void EnsureHdrp()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(HdrpAssetPath);
            if (pipeline == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(HdrpAssetPath)!);
                pipeline = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(pipeline, HdrpAssetPath);
            }

            // Features the look depends on (ADR-0021). Serialized access: the settings struct has no public setter.
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_RenderPipelineSettings.supportVolumetricClouds").boolValue = true;
            serialized.FindProperty("m_RenderPipelineSettings.supportSSR").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = pipeline;
            var active = QualitySettings.GetQualityLevel();
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }

            QualitySettings.SetQualityLevel(active, false);
            EnsureHdrpGlobalSettings();
        }

        /// <summary>
        /// HDRP will not render without its global settings asset. The HDRP Wizard creates it through
        /// <c>HDRenderPipelineGlobalSettings.Ensure</c>, which is internal — so the scaffold calls the
        /// same method by reflection and fails loudly if an HDRP upgrade moves it.
        /// </summary>
        static void EnsureHdrpGlobalSettings()
        {
            const string typeName = "UnityEngine.Rendering.HighDefinition.HDRenderPipelineGlobalSettings";
            var type = typeof(HDRenderPipelineAsset).Assembly.GetType(typeName)
                ?? throw new System.InvalidOperationException($"{typeName} not found. HDRP changed; update {nameof(SpatiumProjectSetup)}.");
            var ensure = type.GetMethod("Ensure", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new System.InvalidOperationException($"{typeName}.Ensure not found. HDRP changed; update {nameof(SpatiumProjectSetup)}.");
            if (ensure.Invoke(null, new object[] { true }) == null)
            {
                throw new System.InvalidOperationException("HDRP global settings could not be created.");
            }
        }

        static void EnsureScenes()
        {
            Directory.CreateDirectory(Root + "/Scenes");

            if (!File.Exists(BootScenePath))
            {
                // Boot is deliberately empty: the root scope is preloaded, and the flow loads the sandbox.
                var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(boot, BootScenePath);
            }

            EnsureLayer(SandboxSceneBuilder.MapLayerName, 8);

            // The sandbox scene is generated: content first (it references the assets), then the scene.
            Content.UniverseContentBuilder.Build();
            Content.VehicleContentBuilder.Build(); // parts → art import → vehicles
            Content.UiContentBuilder.Build();
            Content.CockpitContentBuilder.Build(); // interiors (after the art: Art/Interiors) and the displays' panels (after the UI theme)
            Content.EntryLookContentBuilder.Build(); // entry plasma, splash, ocean, canopies (after the art's puff and the universe's Earth)
            Content.PresentationContentBuilder.Build();
            Content.AudioContentBuilder.Build();
            SandboxSceneBuilder.Build(SandboxScenePath);
            EntrySceneBuilder.Build(EntryScenePath);
            AssemblySceneBuilder.Build(AssemblyScenePath);
            CompanySceneBuilder.Build(CompanyScenePath);
            WatchSceneBuilder.Build(WatchScenePath);

            // Only Boot is a build scene; the sandbox loads through Addressables (rules Sec.8).
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScenePath, true) };
        }

        static void EnsureLayer(string name, int index)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layer = tagManager.FindProperty("layers").GetArrayElementAtIndex(index);
            if (layer.stringValue != name)
            {
                layer.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void EnsureAddressables(GameFlowConfig config)
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            // One home for the addresses: the config asset.
            foreach ((string path, string address) in new[]
                     {
                         (SandboxScenePath, config.SandboxSceneAddress), (EntryScenePath, config.EntrySceneAddress),
                         (AssemblyScenePath, config.AssemblySceneAddress), (CompanyScenePath, config.CompanySceneAddress),
                         (WatchScenePath, config.WatchSceneAddress),
                     })
            {
                var guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid))
                {
                    throw new System.InvalidOperationException($"{path} is not imported; cannot make it addressable.");
                }

                var entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
                entry.address = address;
            }

            // Used by both the scene bundle and the content bundle (Addressables' duplicate-dependency analysis, S6 T7): addressable once, so
            // the scenes reference the content bundle's copy instead of carrying their own (the 16k Earth map, HDRP Lit's variants).
            foreach ((string path, string address) in SharedDependencies)
            {
                var guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid))
                {
                    throw new System.InvalidOperationException($"{path} is not imported; cannot make it addressable.");
                }

                settings.CreateOrMoveEntry(guid, settings.DefaultGroup).address = address;
            }

            EditorUtility.SetDirty(settings);
        }

        static readonly (string path, string address)[] SharedDependencies =
        {
            (Root + "/Art/Planets/Earth/earth_day.jpg", "Shared/earth_day"),
            ("Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.shader", "Shared/HDRP_Lit"),
            ("Packages/com.unity.render-pipelines.high-definition/Runtime/Material/FallbackError.shader", "Shared/HDRP_FallbackError"),
            ("Packages/com.unity.render-pipelines.core/Runtime/RenderPipelineResources/FallbackShader.shader", "Shared/SRP_FallbackShader"),
        };

        /// <summary>The desktop player settings this builder owns; the player build (<c>PlayerBuild</c>) re-asserts them before it builds.</summary>
        public static void ApplyPlayerSettings()
        {
            var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
            PlayerSettings.companyName = "benefrat";
            PlayerSettings.productName = "Spatium";
            PlayerSettings.SetApplicationIdentifier(standalone, "com.benefrat.spatium");
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.colorSpace = ColorSpace.Linear; // HDRP requires linear
            // macOS renders through Metal only (ADR-0004): pinned, not the editor's default list.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });
        }
    }
}
