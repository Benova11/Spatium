using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The material a part without art is drawn with (S6 T7): a plain HDRP/Lit white, an addressable asset named in the vehicle effects
    /// asset, so the player never looks a shader up by name (<c>Shader.Find</c> finds only shaders already loaded or always included, and a
    /// runtime-built material's variant may have been stripped). Run by the art import.
    /// </summary>
    static class PartPlaceholderContent
    {
        const string MaterialPath = "Assets/_Project/Art/Materials/PartPlaceholder.mat";
        const string Address = "Materials/PartPlaceholder";

        public static void Build()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.shader.name != "HDRP/Lit")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(MaterialPath);
                }

                if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Materials"))
                {
                    AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
                }

                material = new Material(Shader.Find("HDRP/Lit")) { name = "PartPlaceholder" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.8f));
            material.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(material);
            ArtImportBuilder.MakeAddressable(material, Address);

            var effects = ContentUtil.LoadOrCreate<VehicleEffectsAsset>(ArtImportBuilder.VehicleEffectsPath, out _);
            effects.EditorAuthorPartPlaceholder(Address);
            EditorUtility.SetDirty(effects);
        }
    }
}
