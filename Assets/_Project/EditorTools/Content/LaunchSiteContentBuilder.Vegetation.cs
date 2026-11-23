using System.Collections.Generic;
using System.IO;
using Spatium.Gameplay.Sites;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The site's vegetation at eye level (S6 T10): procedural plant meshes generated here — real geometry, not alpha cards (an alpha-
    /// tested card needs TAA or alpha-to-coverage to look right in a still frame; thin triangles antialias with the frame's SMAA) — a clump of
    /// grass blades, a saw palmetto (fans of fronds on short stalks), a scrub bush (wax myrtle / scrub oak: a leafy mound) and sea oats on the
    /// dunes; and the site's vegetation map (RGBA half: the natural ground's height and the three densities, from the same layout, coast and
    /// roads the ground shader draws). <see cref="SiteVegetationPresenter"/> scatters them in tiles round the camera. A perimeter fence round
    /// the pad (posts, a top rail and two wires as geometry; gaps where the roads cross it) is part of the same piece.
    /// </summary>
    public static partial class LaunchSiteContentBuilder
    {
        public const string VegetationAddress = "Facilities/site_vegetation";
        const string VegetationPrefabPath = "Assets/_Project/Prefabs/Facilities/site_vegetation.prefab";
        const string VegetationFolder = Folder + "/Vegetation";
        const int VegetationMapSize = 512;

        static void BuildVegetation(Layout layout, float coastOffset, float apronHalfSize)
        {
            Directory.CreateDirectory(VegetationFolder);
            Texture2D map = VegetationMap(layout, coastOffset, apronHalfSize);
            var rng = new System.Random(4127);
            Mesh[] clumps =
            {
                SaveMesh(GrassClump(rng, 16, 0.45f, 0.85f), "Grass"),
                SaveMesh(Palmetto(rng), "Palmetto"),
                SaveMesh(Bush(rng), "Bush"),
                SaveMesh(GrassClump(rng, 12, 0.9f, 1.4f), "SeaOats"),
            };
            Material[] materials =
            {
                PlantMaterial("Grass", new Color(0.30f, 0.33f, 0.13f)),
                PlantMaterial("Palmetto", new Color(0.17f, 0.24f, 0.10f)),
                PlantMaterial("Bush", new Color(0.13f, 0.17f, 0.08f)),
                PlantMaterial("SeaOats", new Color(0.52f, 0.47f, 0.28f)),
            };

            Mesh fence = SaveMesh(Fence(layout, coastOffset, apronHalfSize), "Fence");
            Material fenceMaterial = FenceMaterial();

            var root = new GameObject("site_vegetation");
            try
            {
                var fenceObject = new GameObject("Fence");
                fenceObject.transform.SetParent(root.transform, false);
                fenceObject.AddComponent<MeshFilter>().sharedMesh = fence;
                var fenceRenderer = fenceObject.AddComponent<MeshRenderer>();
                fenceRenderer.sharedMaterial = fenceMaterial;
                fenceRenderer.shadowCastingMode = ShadowCastingMode.On;

                var view = root.AddComponent<SiteVegetationView>();
                ContentUtil.Write(view, ("_map", map), ("_mapExtent", MapExtent));
                ContentUtil.WriteList(view, "_clumps", clumps);
                ContentUtil.WriteList(view, "_materials", materials);
                Directory.CreateDirectory(Path.GetDirectoryName(VegetationPrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, VegetationPrefabPath), VegetationAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>R: the natural ground's height (m); G: shrubs (palmetto and scrub); B: grass; A: sea oats. Densities are clumps per 2.5 m cell.</summary>
        static Texture2D VegetationMap(Layout layout, float coastOffset, float apronHalfSize)
        {
            string path = VegetationFolder + "/VegetationMap.asset";
            var texture = new Texture2D(VegetationMapSize, VegetationMapSize, TextureFormat.RGBAHalf, false, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "VegetationMap",
            };
            var pixels = new Color[VegetationMapSize * VegetationMapSize];
            float texel = 2f * MapExtent / VegetationMapSize;
            for (int j = 0; j < VegetationMapSize; j++)
            {
                float y = -MapExtent + (j + 0.5f) * texel;
                for (int i = 0; i < VegetationMapSize; i++)
                {
                    float x = -MapExtent + (i + 0.5f) * texel;
                    float height = NaturalHeight(x, y, coastOffset, layout);
                    float seaward = x - CoastLine(y, coastOffset);
                    float road = float.MaxValue, crawler = float.MaxValue;
                    var p = new Vector2(x, y);
                    foreach (Segment s in layout.Roads)
                    {
                        float d = DistanceToSegment(p, s.A, s.B);
                        if (s.Crawler) crawler = Mathf.Min(crawler, d); else road = Mathf.Min(road, d);
                    }

                    float pad = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - apronHalfSize;
                    float shrubs = 0.32f, grass = 0.22f, oats = 0f;
                    // Dense along the roads' verges and round the pad's perimeter; none on the pavements, the crawlerway, the apron.
                    float verge = Mathf.Clamp01(1f - Mathf.Abs(road - 11f) / 7f) + Mathf.Clamp01(1f - Mathf.Abs(crawler - 26f) / 6f);
                    grass += 0.65f * Mathf.Clamp01(verge);
                    float perimeter = Mathf.Clamp01(1f - Mathf.Abs(pad - 120f) / 90f);
                    grass += 0.5f * perimeter;
                    shrubs += 0.25f * perimeter;
                    if (road < 5.5f || crawler < 20f || pad < 40f)
                    {
                        shrubs = grass = 0f;
                    }

                    // Wet swales: marsh grass, no shrubs.
                    if (height < 1.2f && seaward < -160f)
                    {
                        grass = 0.6f;
                        shrubs = 0f;
                    }

                    // The foredune: sea oats and a few palmettos; the beach bare.
                    if (seaward > -260f)
                    {
                        float dune = Mathf.Clamp01((seaward + 260f) / 60f) * Mathf.Clamp01((-60f - seaward) / 30f);
                        oats = 0.7f * dune;
                        shrubs *= 1f - 0.7f * Mathf.Clamp01((seaward + 260f) / 60f);
                        grass *= 1f - Mathf.Clamp01((seaward + 200f) / 60f);
                        if (seaward > -60f)
                        {
                            shrubs = grass = oats = 0f;
                        }
                    }

                    pixels[j * VegetationMapSize + i] = new Color(height, shrubs, grass, oats);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(texture, existing);
                Object.DestroyImmediate(texture);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{VegetationFolder}/{name}.asset";
            mesh.name = name;
            mesh.RecalculateBounds();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material PlantMaterial(string name, Color albedo)
        {
            string path = $"{VegetationFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", albedo.gamma);
            material.SetFloat("_Smoothness", 0.2f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetFloat("_DoubleSidedNormalMode", 1f);
            material.SetFloat("_CullMode", 0f);
            material.SetFloat("_CullModeForward", 0f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material FenceMaterial()
        {
            string path = $"{VegetationFolder}/Fence.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.42f, 0.43f, 0.42f).gamma);
            material.SetFloat("_Metallic", 0.8f);
            material.SetFloat("_Smoothness", 0.45f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- the plants -----------------------------------------------------------------------------------------------------------------

        sealed class MeshBuilder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A thin blade (triangle strip of quads narrowing to a tip): base, the way it leans and bends, its width; normals toward the
            /// sky a little (a blade lit through from either side reads lighter, not black on its far face).</summary>
            public void Blade(Vector3 root, Vector3 direction, Vector3 bend, float length, float width, int segments)
            {
                Vector3 side = Vector3.Cross(direction, Vector3.up);
                side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
                Vector3 normal = (Vector3.Cross(side, direction).normalized + Vector3.up * 0.8f).normalized;
                int start = Vertices.Count;
                for (int k = 0; k <= segments; k++)
                {
                    float t = k / (float)segments;
                    Vector3 centre = root + direction * (length * t) + bend * (length * t * t);
                    float w = width * (1f - t) * 0.5f;
                    Vertices.Add(centre - side * w);
                    Vertices.Add(centre + side * w);
                    Normals.Add(normal);
                    Normals.Add(normal);
                }

                for (int k = 0; k < segments; k++)
                {
                    int a = start + 2 * k;
                    Triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }

            public Mesh Build()
            {
                var mesh = new Mesh();
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetTriangles(Triangles, 0);
                return mesh;
            }
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Mesh GrassClump(System.Random rng, int blades, float minHeight, float maxHeight)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < blades; i++)
            {
                float angle = Range(rng, 0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 root = out_ * Range(rng, 0f, 0.12f);
                Vector3 direction = (Vector3.up + out_ * Range(rng, 0.1f, 0.45f)).normalized;
                m.Blade(root, direction, out_ * Range(rng, 0.1f, 0.35f), Range(rng, minHeight, maxHeight), Range(rng, 0.02f, 0.035f), 3);
            }

            return m.Build();
        }

        static Mesh Palmetto(System.Random rng)
        {
            var m = new MeshBuilder();
            for (int f = 0; f < 9; f++)
            {
                float angle = Range(rng, 0f, Mathf.PI * 2f);
                var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // The stalk, then a fan of leaflets from its end.
                Vector3 stalkDir = (Vector3.up * 1.6f + out_).normalized;
                float stalk = Range(rng, 0.4f, 0.75f);
                m.Blade(Vector3.zero, stalkDir, Vector3.zero, stalk, 0.03f, 1);
                Vector3 hub = stalkDir * stalk;
                for (int l = 0; l < 7; l++)
                {
                    float spread = (l - 3f) / 3f * 0.9f;
                    Vector3 across = Vector3.Cross(stalkDir, Vector3.up).normalized;
                    Vector3 dir = (stalkDir + across * spread + out_ * 0.3f).normalized;
                    m.Blade(hub, dir, Vector3.down * 0.25f, Range(rng, 0.45f, 0.6f), 0.06f, 2);
                }
            }

            return m.Build();
        }

        static Mesh Bush(System.Random rng)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 40; i++)
            {
                // Leafy twigs over a low mound: short blades from points inside it, pointing out and up.
                var p = new Vector3(Range(rng, -0.7f, 0.7f), Range(rng, 0.1f, 0.9f), Range(rng, -0.7f, 0.7f));
                p.y *= 1f - 0.5f * (p.x * p.x + p.z * p.z);
                Vector3 dir = (new Vector3(p.x, 0.6f, p.z) + new Vector3(Range(rng, -0.3f, 0.3f), 0f, Range(rng, -0.3f, 0.3f))).normalized;
                m.Blade(p, dir, Vector3.zero, Range(rng, 0.25f, 0.45f), Range(rng, 0.14f, 0.22f), 1);
            }

            return m.Build();
        }

        /// <summary>A security fence round the pad: 3 m posts every 4 m, a top rail and two wires, gaps where the roads cross it.</summary>
        static Mesh Fence(Layout layout, float coastOffset, float apronHalfSize)
        {
            var m = new MeshBuilder();
            float half = apronHalfSize + 330f;
            Vector2[] corners = { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) };
            for (int c = 0; c < 4; c++)
            {
                Vector2 a = corners[c], b = corners[(c + 1) % 4];
                float length = Vector2.Distance(a, b);
                Vector2 dir = (b - a) / length;
                for (float s = 0f; s < length; s += 4f)
                {
                    Vector2 p = a + dir * s;
                    bool gap = false;
                    foreach (Segment road in layout.Roads)
                    {
                        gap |= DistanceToSegment(p, road.A, road.B) < (road.Crawler ? 24f : 7f);
                    }

                    if (gap)
                    {
                        continue;
                    }

                    float h = NaturalHeight(p.x, p.y, coastOffset, layout);
                    var foot = new Vector3(p.x, h - 0.2f, p.y);
                    Box(m, foot + Vector3.up * 1.6f, new Vector3(0.06f, 3.2f, 0.06f));
                    Vector3 next = new Vector3(p.x + dir.x * 4f, NaturalHeight(p.x + dir.x * 4f, p.y + dir.y * 4f, coastOffset, layout) - 0.2f, p.y + dir.y * 4f);
                    foreach (float z in new[] { 1.0f, 2.0f, 3.0f })
                    {
                        Bar(m, foot + Vector3.up * z, next + Vector3.up * z, z > 2.5f ? 0.045f : 0.012f);
                    }
                }
            }

            Mesh mesh = m.Build();
            mesh.indexFormat = IndexFormat.UInt32;
            return mesh;
        }

        static void Box(MeshBuilder m, Vector3 centre, Vector3 size) => Bar(m, centre - Vector3.up * size.y * 0.5f, centre + Vector3.up * size.y * 0.5f, size.x * 0.5f);

        /// <summary>A square bar from a to b, half-width r.</summary>
        static void Bar(MeshBuilder m, Vector3 a, Vector3 b, float r)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized * r;
            Vector3 v = Vector3.Cross(dir, u).normalized * r;
            Vector3[] offsets = { u + v, u - v, -u - v, -u + v };
            for (int f = 0; f < 4; f++)
            {
                Vector3 o0 = offsets[f], o1 = offsets[(f + 1) % 4];
                Vector3 normal = (o0 + o1).normalized;
                int start = m.Vertices.Count;
                m.Vertices.AddRange(new[] { a + o0, a + o1, b + o0, b + o1 });
                m.Normals.AddRange(new[] { normal, normal, normal, normal });
                m.Triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
            }
        }
    }
}
