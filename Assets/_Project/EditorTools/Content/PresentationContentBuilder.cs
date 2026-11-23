using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the settings assets that hold the simulation's and the scene presentation's tunables (rules §9): the
    /// simulation (seeded from Core's design values), the local scene window, the sky and the "High" graphics quality tier. Creates what is missing;
    /// <c>-forceContent</c> resets them to the seeds. After that, the assets are the home of their numbers.
    /// </summary>
    public static class PresentationContentBuilder
    {
        const string Config = "Assets/_Project/ScriptableObjects/Config/";
        public const string SimulationSettingsPath = Config + "SimulationSettings.asset";
        public const string ScenePresentationPath = Config + "ScenePresentationSettings.asset";
        public const string SkySettingsPath = Config + "SkySettings.asset";
        public const string GraphicsQualityHighPath = Config + "Quality/GraphicsQualityHigh.asset";

        /// <summary>The Low and Medium tiers (living-vehicle UX §12, S6 T6b): the player's choice picks among the three.</summary>
        public const string GraphicsQualityLowPath = Config + "Quality/GraphicsQualityLow.asset";
        public const string GraphicsQualityMediumPath = Config + "Quality/GraphicsQualityMedium.asset";

        /// <summary>The three tiers in the settings' order (Low, Medium, High).</summary>
        public static readonly string[] GraphicsQualityPaths = { GraphicsQualityLowPath, GraphicsQualityMediumPath, GraphicsQualityHighPath };
        public const string PlanningSettingsPath = Config + "PlanningSettings.asset";
        public const string TerrainSettingsPath = Config + "TerrainSettings.asset";

        [MenuItem("Spatium/Content/Build presentation settings")]
        public static void Build()
        {
            Seed<SimulationSettingsAsset>(SimulationSettingsPath);
            Seed<ScenePresentationSettings>(ScenePresentationPath);
            Seed<SkySettings>(SkySettingsPath);
            Seed<GraphicsQualityTier>(GraphicsQualityHighPath); // the "High" tier: the type's seeded values
            // Lower tiers: smaller sun shadow maps, a nearer shadow reach, the painted cloud layer, coarser terrain (S6 T6b).
            Tier(GraphicsQualityMediumPath, 2048, 900f, true, 0.45);
            Tier(GraphicsQualityLowPath, 1024, 450f, false, 0.7);
            Seed<Spatium.Gameplay.Planning.PlanningSettingsAsset>(PlanningSettingsPath);
            Seed<Spatium.Gameplay.Terrain.TerrainSettings>(TerrainSettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[PresentationContentBuilder] Settings ready.");
        }

        /// <summary>A tier written with its values when created (or forced); an existing one keeps its tuning.</summary>
        static void Tier(string path, int sunShadowResolution, float maxShadowDistance, bool volumetricClouds, double terrainSplitRatio)
        {
            GraphicsQualityTier tier = ContentUtil.LoadOrCreate<GraphicsQualityTier>(path, out bool created);
            if (created || ContentUtil.Force)
            {
                ContentUtil.Write(tier, ("_sunShadowResolution", sunShadowResolution), ("_maxShadowDistance", maxShadowDistance),
                    ("_volumetricClouds", volumetricClouds), ("_terrainSplitRatio", terrainSplitRatio));
            }
        }

        /// <summary>A new asset carries its type's seeded values; forced, an existing one is reset to them.</summary>
        static void Seed<T>(string path) where T : ScriptableObject
        {
            T asset = ContentUtil.LoadOrCreate<T>(path, out bool created);
            if (created || !ContentUtil.Force)
            {
                return;
            }

            T seed = ScriptableObject.CreateInstance<T>();
            EditorUtility.CopySerialized(seed, asset);
            Object.DestroyImmediate(seed);
            EditorUtility.SetDirty(asset);
        }
    }
}
