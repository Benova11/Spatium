using System.IO;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The exhaust column (S6 T10): its tunables (<see cref="ExhaustColumnSettings"/>, referenced by the launch look's settings), its
    /// material (Spatium/FX/ExhaustColumn with the cloud's billow noise) and its addressable prefab (an <see cref="ExhaustColumnView"/>
    /// on a mesh renderer), named in the vehicle effects asset. Run by the art import after the exhaust trail.
    /// </summary>
    static class ExhaustColumnContent
    {
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/Config/ExhaustColumnSettings.asset";
        const string MaterialPath = "Assets/_Project/Art/FX/ExhaustColumn.mat";
        const string PrefabPath = "Assets/_Project/Prefabs/FX/ExhaustColumn.prefab";
        const string Address = "FX/ExhaustColumn";

        public static void Build()
        {
            var settings = ContentUtil.LoadOrCreateSettings<ExhaustColumnSettings>(SettingsPath);
            var look = AssetDatabase.LoadAssetAtPath<LaunchLookSettings>(LaunchSiteContentBuilder.SettingsPath);
            if (look != null)
            {
                ContentUtil.Write(look, ("_exhaustColumn", settings));
                EditorUtility.SetDirty(look);
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.shader.name != "Spatium/FX/ExhaustColumn")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(MaterialPath);
                }

                material = new Material(Shader.Find("Spatium/FX/ExhaustColumn"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_Noise", LaunchCloudContent.BillowNoise());
            material.SetFloat("_EddyScale", 8.0f);
            material.SetFloat("_Erosion", 0.35f);
            material.SetFloat("_Forward", 0.55f);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);

            var root = new GameObject("ExhaustColumn");
            try
            {
                var filter = root.AddComponent<MeshFilter>();
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                var view = root.AddComponent<ExhaustColumnView>();
                ContentUtil.Write(view, ("_filter", filter), ("_renderer", renderer));
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath), Address);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var effects = ContentUtil.LoadOrCreate<VehicleEffectsAsset>(ArtImportBuilder.VehicleEffectsPath, out _);
            effects.EditorAuthorColumn(Address);
            EditorUtility.SetDirty(effects);
        }
    }
}
