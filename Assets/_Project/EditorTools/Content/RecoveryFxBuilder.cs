using System.Collections.Generic;
using System.IO;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The recovery effects (S5 T5; UX return-and-entry §10 — functional, not final look: a later look task replaces meshes and materials):
    /// <c>FX/Parachute</c>, a set of up to three canopies (a unit dome, double-sided lit cloth, white and orange gores implied by one colour)
    /// with their risers, and <c>FX/SeaPatch</c>, a lit disc of open sea laid under a vehicle on the water. Both addressable; their addresses
    /// written to the vehicle effects asset. Called by <see cref="ArtImportBuilder.Build"/>.
    /// </summary>
    static class RecoveryFxBuilder
    {
        const string FxRoot = "Assets/_Project/Art/FX";
        const string PrefabRoot = "Assets/_Project/Prefabs/FX";
        public const string ParachuteAddress = "FX/Parachute";
        public const string SeaPatchAddress = "FX/SeaPatch";

        public static void Build()
        {
            Mesh dome = SaveMesh(Dome(), "ParachuteDome");
            Mesh disc = SaveMesh(Disc(), "SeaDisc");
            Material open = Lit("ParachuteCanopy", new Color(0.93f, 0.55f, 0.24f), 0.2f, true);
            Material torn = Lit("ParachuteTorn", new Color(0.45f, 0.3f, 0.22f), 0.1f, true);
            Material riser = Lit("ParachuteRiser", new Color(0.85f, 0.85f, 0.82f), 0.2f, true);
            Material sea = Lit("SeaPatch", new Color(0.03f, 0.11f, 0.17f), 0.85f, false);
            var effects = ContentUtil.LoadOrCreate<VehicleEffectsAsset>(ArtImportBuilder.VehicleEffectsPath, out _);
            BuildParachute(dome, open, torn, riser);
            BuildSeaPatch(disc, sea);
            effects.EditorAuthorRecovery(ParachuteAddress, SeaPatchAddress);
            EditorUtility.SetDirty(effects);
        }

        static void BuildParachute(Mesh dome, Material open, Material torn, Material riser)
        {
            var root = new GameObject("Parachute");
            try
            {
                var canopies = new Transform[ParachuteCanopyView.MaxCanopies];
                var risers = new LineRenderer[ParachuteCanopyView.MaxCanopies];
                for (int i = 0; i < canopies.Length; i++)
                {
                    var canopy = new GameObject("Canopy " + i);
                    canopy.transform.SetParent(root.transform, false);
                    canopy.AddComponent<MeshFilter>().sharedMesh = dome;
                    var renderer = canopy.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = open;
                    canopies[i] = canopy.transform;

                    var line = new GameObject("Riser " + i).AddComponent<LineRenderer>();
                    line.transform.SetParent(root.transform, false);
                    line.sharedMaterial = riser;
                    line.useWorldSpace = true;
                    line.widthMultiplier = 0.08f;
                    line.positionCount = 2;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    risers[i] = line;
                }

                var view = root.AddComponent<ParachuteCanopyView>();
                view.EditorAuthor(canopies, risers, open, torn);
                Save(root, "Parachute", ParachuteAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void BuildSeaPatch(Mesh disc, Material sea)
        {
            var root = new GameObject("SeaPatch");
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = disc;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = sea;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                root.AddComponent<SeaPatchView>();
                Save(root, "SeaPatch", SeaPatchAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void Save(GameObject root, string name, string address)
        {
            Directory.CreateDirectory(PrefabRoot);
            ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/" + name + ".prefab"), address);
        }

        /// <summary>A unit dome: 1 m across its mouth (at z = 0, open toward +z), 1 m deep to its apex at z = −1; normals outward.</summary>
        static Mesh Dome()
        {
            const int rings = 8, segments = 24;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = r / (float)rings * Mathf.PI * 0.5f;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = s / (float)segments * Mathf.PI * 2f;
                    var p = new Vector3(0.5f * Mathf.Sin(phi) * Mathf.Cos(theta), 0.5f * Mathf.Sin(phi) * Mathf.Sin(theta), -Mathf.Cos(phi));
                    vertices.Add(p);
                    normals.Add(new Vector3(p.x * 2f, p.y * 2f, p.z).normalized);
                }
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + segments + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = "ParachuteDome" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat disc, 1 m in radius in the XZ plane (normal +Y), in rings so it shades smoothly far out.</summary>
        static Mesh Disc()
        {
            const int segments = 64;
            var vertices = new List<Vector3> { Vector3.zero };
            var normals = new List<Vector3> { Vector3.up };
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float theta = s / (float)segments * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)));
                normals.Add(Vector3.up);
                if (s > 0)
                {
                    triangles.Add(0);
                    triangles.Add(s + 1);
                    triangles.Add(s);
                }
            }

            var mesh = new Mesh { name = "SeaDisc" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = FxRoot + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                Directory.CreateDirectory(FxRoot);
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Material Lit(string name, Color colour, float smoothness, bool doubleSided)
        {
            string path = FxRoot + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(FxRoot);
                material = new Material(Shader.Find("HDRP/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_DoubleSidedEnable", doubleSided ? 1f : 0f);
            material.SetFloat("_CullMode", (float)(doubleSided ? CullMode.Off : CullMode.Back));
            material.SetFloat("_CullModeForward", (float)(doubleSided ? CullMode.Off : CullMode.Back));
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
