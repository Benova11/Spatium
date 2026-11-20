using System.IO;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>Helpers shared by the content builders: create-or-load assets and write serialized fields.</summary>
    static class ContentUtil
    {
        /// <summary>True when content builders must overwrite existing assets (<c>-forceContent</c> on the command line).</summary>
        public static bool Force => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forceContent") >= 0;

        public static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (created)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        public static void Write(Object target, params (string field, object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, object value) in values)
            {
                SerializedProperty property = serialized.FindProperty(field)
                    ?? throw new System.InvalidOperationException($"{target.GetType().Name} has no serialized field '{field}'.");
                switch (value)
                {
                    case double d: property.doubleValue = d; break;
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case bool b: property.boolValue = b; break;
                    case string s: property.stringValue = s; break;
                    case Color c: property.colorValue = c; break;
                    case Vector3 v: property.vector3Value = v; break;
                    case Object o: property.objectReferenceValue = o; break;
                    case null: property.objectReferenceValue = null; break;
                    default: throw new System.InvalidOperationException($"Unsupported value type {value.GetType().Name} for '{field}'.");
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        public static void WriteList(Object target, string field, Object[] items)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            property.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        public static Texture ImportTexture(string path, int maxSize, bool srgb, bool cube)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path)
                ?? throw new System.InvalidOperationException($"Texture not found: {path}");
            bool changed = importer.maxTextureSize != maxSize || importer.sRGBTexture != srgb
                || (importer.textureShape == TextureImporterShape.TextureCube) != cube || importer.anisoLevel != 8
                || importer.wrapModeV != TextureWrapMode.Clamp || importer.npotScale != TextureImporterNPOTScale.None;
            if (changed)
            {
                importer.maxTextureSize = maxSize;
                importer.sRGBTexture = srgb;
                importer.textureShape = cube ? TextureImporterShape.TextureCube : TextureImporterShape.Texture2D;
                if (cube)
                {
                    importer.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                }

                importer.mipmapEnabled = true;
                importer.anisoLevel = 8;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }
    }
}
