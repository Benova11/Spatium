using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Bodies;
using Spatium.Services.Rendering;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The Moon's look (Sprint 4 T7), run after the universe content: the relief normal map baked from LOLA LDEM_16 for the sky
    /// shader's far Moon, the regolith material of the near-surface terrain patches, the Moon sky material's relief and
    /// photometry, the bodies' geometric albedos (the light a companion reflects) and the Moon's lowest ground. The normal map
    /// is baked only when missing (delete it to re-bake); the material values are this builder's and are written every run.
    /// </summary>
    public static class LunarSurfaceBuilder
    {
        const string Moon = "Assets/_Project/Art/Planets/Moon/";
        public const string ReliefNormalPath = Moon + "moon_relief_normal.png";

        /// <summary>
        /// The far Moon's relief as heights (Sprint 6 T2): a 16-bit greyscale map at LDEM_16's own grid (5760 × 2880, 1.9 km at the
        /// equator), so the sky shader takes its slopes from bicubically filtered heights — the 8-bit normal map's quantisation steps
        /// drew bands under a grazing Sun. Heights from <see cref="ReliefFloor"/> over <see cref="ReliefSpan"/> (0.3 m a step).
        /// </summary>
        public const string ReliefHeightPath = Moon + "moon_relief_height.png";
        const int ReliefWidth = 5760, ReliefHeight = 2880;
        const double ReliefFloor = -9300.0, ReliefSpan = 20300.0;
        public const string RegolithMaterialPath = Moon + "Regolith.mat";
        const string Ldem16Path = Moon + "moon_lola_ldem16.bytes";
        const string AlbedoPath = Moon + "moon_color.jpg";

        /// <summary>
        /// The mosaic is a stretched colour product (mare ≈ 0.087, highlands ≈ 0.31 linear): raised to this power and scaled, mare
        /// come out near a normal albedo of 0.07 and highlands near 0.17 (a contrast of about 2.4, as measured).
        /// </summary>
        const float AlbedoContrast = 0.7f, AlbedoScale = 0.39f;

        /// <summary>
        /// The regolith's photometry and procedural detail (RegolithSurface.hlsl), written every run. Opposition surge after Hapke
        /// (B0 ≈ 0.4, h ≈ 0.07 for mare); craters at a crater-density near equilibrium for every size class, depth/diameter 0.12
        /// on average (fresh 0.15–0.2, degraded less); slopes of a few degrees at metre scales.
        /// </summary>
        static readonly (string, float)[] RegolithLook =
        {
            ("_LunarWeight", 1f), ("_OppositionAmplitude", 0.4f), ("_OppositionWidth", 0.07f),
            ("_CraterDensity", 0.26f), ("_CraterDepth", 0.12f), ("_UndulationSlope", 0.035f), ("_GrainSlope", 0.05f),
            ("_ShadowFill", 0.08f), ("_HorizonSoftness", 0.05f), ("_RegolithSmoothness", 0.08f),
        };

        /// <summary>
        /// The sky pass's radiance calibration (PlanetSky.shader <c>_SkyRadianceCalibration</c>): HDRP scales the sky by its
        /// intensity, which at "Exposure 0" is 1/1.2 (ColorUtils.ConvertEV100ToExposure); lit geometry is not. Undone where the sky
        /// must match geometry — the airless ground (checked at the 400 km hand-over, moon_far 05/06) and the companions.
        /// </summary>
        const float SkyRadianceCalibration = 1.2f;

        /// <summary>Geometric albedos (Mallama 2017 for the Earth, 0.434; the Moon 0.12).</summary>
        const float MoonGeometricAlbedo = 0.12f, EarthGeometricAlbedo = 0.434f;

        /// <summary>The lowest LOLA ground below the 1,737.4 km datum (Smith et al. 2010: −9.13 km), with room for interpolation overshoot.</summary>
        const double MoonLowestGround = -9200.0;

        public static void Build(CelestialBodyAsset moon, CelestialBodyAsset earth)
        {
            Texture relief = BakeReliefNormals(moon.Radius);
            Texture heights = BakeReliefHeights(moon.Radius);
            Texture albedo = ContentUtil.ImportTexture(AlbedoPath, 8192, true, false);

            SkyPlanetProfile moonSky = moon.SkyProfile;
            Material sky = moonSky.PlanetMaterial;
            if (relief != null)
            {
                sky.SetTexture("_SurfaceNormal", relief);
                sky.SetFloat("_HasSurfaceNormal", 1f);
            }

            if (heights != null)
            {
                // The sky shader's own relief: slopes from the heights (the normal map stays for the companion's small disc).
                sky.SetTexture("_SurfaceHeight", heights);
                sky.SetVector("_SurfaceHeightRange", new Vector4((float)ReliefFloor, (float)ReliefSpan, (float)moon.Radius, 0f));
                sky.SetFloat("_HasSurfaceHeight", 1f);
            }

            sky.SetFloat("_LunarPhotometry", 1f);
            sky.SetFloat("_Airless", 1f);
            sky.SetFloat("_SkyRadianceCalibration", SkyRadianceCalibration);
            sky.SetFloat("_SurfaceContrast", AlbedoContrast);
            // A float, not the tint colour: a colour property is linearised from sRGB on its way to the GPU.
            sky.SetColor("_SurfaceTint", Color.white);
            sky.SetFloat("_SurfaceScale", AlbedoScale);
            EditorUtility.SetDirty(sky);

            Material regolith = RegolithMaterial();
            regolith.SetTexture("_MoonAlbedo", albedo);
            regolith.SetFloat("_AlbedoContrast", AlbedoContrast);
            regolith.SetFloat("_AlbedoScale", AlbedoScale);
            foreach ((string property, float value) in RegolithLook)
            {
                regolith.SetFloat(property, value);
            }

            EditorUtility.SetDirty(regolith);

            ContentUtil.Write(moonSky, ("_surfaceMaterial", regolith), ("_geometricAlbedo", MoonGeometricAlbedo),
                ("_rockMaterial", RockMaterial()), ("_bloomIntensity", 0.015f), ("_bloomScatter", 0.35f));
            WriteRockMeshes(moonSky);
            // Earthshine's colour: the Earth's reflectance is blue-heavy (Rayleigh, the oceans) — about 0.8 : 0.9 : 1.15 of sunlight's.
            ContentUtil.Write(earth.SkyProfile, ("_geometricAlbedo", EarthGeometricAlbedo), ("_reflectedColour", new Color(0.80f, 0.92f, 1.18f)));
            // The Earth's sky draws the Moon as its companion: the same calibration (its own ground keeps its look).
            earth.SkyProfile.PlanetMaterial.SetFloat("_SkyRadianceCalibration", SkyRadianceCalibration);
            EditorUtility.SetDirty(earth.SkyProfile.PlanetMaterial);
            ContentUtil.Write(moon, ("_lowestGround", MoonLowestGround));
        }

        const string RocksFolder = Moon + "Rocks/";
        const int RockShapes = 8;

        /// <summary>Lunar rocks: a little brighter than the soil they sit in (albedo ≈ 0.16, breccia and basalt), rough, no texture.</summary>
        static Material RockMaterial()
        {
            string path = RocksFolder + "Rock.mat";
            System.IO.Directory.CreateDirectory(RocksFolder);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit")) { name = "Rock" };
                AssetDatabase.CreateAsset(material, path);
            }

            // A colour property is sRGB-encoded: 0.44 is a linear albedo of about 0.16.
            material.SetColor("_BaseColor", new Color(0.44f, 0.43f, 0.41f, 1f));
            material.SetFloat("_Smoothness", 0.12f);
            material.SetFloat("_Metallic", 0f);
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The rock shapes: a sphere cut by eight seeded planes (a convex, chunky block with flat facets, as broken rock is),
        /// its base flattened, unit across and unit tall (scaled per rock at run time), flat-shaded.
        /// </summary>
        static void WriteRockMeshes(SkyPlanetProfile profile)
        {
            System.IO.Directory.CreateDirectory(RocksFolder);
            var meshes = new Object[RockShapes];
            var random = new System.Random(7);
            for (int k = 0; k < RockShapes; k++)
            {
                string path = RocksFolder + $"Rock{k}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    mesh = new Mesh { name = $"Rock{k}" };
                    AssetDatabase.CreateAsset(mesh, path);
                }

                FillRock(mesh, random);
                EditorUtility.SetDirty(mesh);
                meshes[k] = mesh;
            }

            ContentUtil.WriteList(profile, "_rockMeshes", meshes);
        }

        static void FillRock(Mesh mesh, System.Random random)
        {
            var planes = new Vector4[8];
            for (int i = 0; i < planes.Length; i++)
            {
                Vector3 n = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f).normalized;
                planes[i] = new Vector4(n.x, n.y, n.z, 0.55f + 0.35f * (float)random.NextDouble());
            }

            // An icosphere (two subdivisions) pulled in to the nearest cut plane along each ray.
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] ico =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var tris = new List<Vector3[]>();
            for (int f = 0; f < faces.Length; f += 3)
            {
                tris.Add(new[] { ico[faces[f]].normalized, ico[faces[f + 1]].normalized, ico[faces[f + 2]].normalized });
            }

            for (int level = 0; level < 2; level++)
            {
                var finer = new List<Vector3[]>();
                foreach (Vector3[] tri in tris)
                {
                    Vector3 a = (tri[0] + tri[1]).normalized, b = (tri[1] + tri[2]).normalized, c = (tri[2] + tri[0]).normalized;
                    finer.Add(new[] { tri[0], a, c });
                    finer.Add(new[] { tri[1], b, a });
                    finer.Add(new[] { tri[2], c, b });
                    finer.Add(new[] { a, b, c });
                }

                tris = finer;
            }

            Vector3 Shape(Vector3 d)
            {
                float r = 1f;
                foreach (Vector4 plane in planes)
                {
                    float along = Vector3.Dot(d, plane);
                    if (along > 1e-3f)
                    {
                        r = Mathf.Min(r, plane.w / along);
                    }
                }

                Vector3 p = d * r;
                // A flatter base (rocks settle on a face): squash what lies below a third of the way down.
                if (p.y < -0.3f)
                {
                    p.y = -0.3f + (p.y + 0.3f) * 0.35f;
                }

                return p;
            }

            foreach (Vector3[] tri in tris)
            {
                // Unity's front faces are clockwise; the icosphere's are counter-clockwise from outside.
                vertices.Add(Shape(tri[0]));
                vertices.Add(Shape(tri[2]));
                vertices.Add(Shape(tri[1]));
                triangles.Add(vertices.Count - 3);
                triangles.Add(vertices.Count - 2);
                triangles.Add(vertices.Count - 1);
            }

            // Unit across and unit tall, standing on its base at the origin's level − its sink is the presenter's.
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (Vector3 v in vertices)
            {
                bounds.Encapsulate(v);
            }

            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 v = vertices[i] - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                vertices[i] = new Vector3(v.x / bounds.size.x, v.y / bounds.size.y, v.z / bounds.size.z);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        static Material RegolithMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RegolithMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Spatium/Terrain/Regolith")) { name = "Regolith" };
                AssetDatabase.CreateAsset(material, RegolithMaterialPath);
            }

            return material;
        }

        /// <summary>
        /// The relief as a tangent-space normal map (east, north, up → R, G, B, encoded 0.5 + 0.5·n), 4096 × 2048 (2.7 km at the
        /// equator, near LDEM_16's 1.9 km: the sky shader draws the Moon only from beyond the terrain's hand-over, 400 km up, where
        /// a texel is a few pixels at most), from the same bicubic field and analytic gradient the contact model uses
        /// (<see cref="TerrainNormal.FromGradient"/>).
        /// </summary>
        static Texture BakeReliefNormals(double radius)
        {
            if (!File.Exists(ReliefNormalPath))
            {
                if (!File.Exists(Ldem16Path))
                {
                    Debug.LogWarning($"[LunarSurfaceBuilder] {Ldem16Path} is missing (Git LFS?): no relief normal map.");
                    return null;
                }

                HeightGrid grid = new HeightGridDecoder().Decode(File.ReadAllBytes(Ldem16Path), radius);
                const int width = 4096, height = 2048;
                var pixels = new Color32[width * height];
                Parallel.For(0, height, row =>
                {
                    // Texture rows run south to north (v = 0 at the south pole).
                    double latitude = (-90.0 + (row + 0.5) * 180.0 / height) * System.Math.PI / 180.0;
                    for (int column = 0; column < width; column++)
                    {
                        double longitude = (-180.0 + (column + 0.5) * 360.0 / width) * System.Math.PI / 180.0;
                        HeightSample sample = grid.Sample(latitude, longitude);
                        double rho = radius + sample.Height;
                        double east = -sample.DLongitude / (rho * System.Math.Max(System.Math.Cos(latitude), 1e-6));
                        double north = -sample.DLatitude / rho;
                        double length = System.Math.Sqrt(east * east + north * north + 1.0);
                        pixels[row * width + column] = new Color32(Encode(east / length), Encode(north / length), Encode(1.0 / length), 255);
                    }
                });

                var texture = new Texture2D(width, height, TextureFormat.RGB24, false, true);
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(ReliefNormalPath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(ReliefNormalPath);
                Debug.Log($"[LunarSurfaceBuilder] Baked {ReliefNormalPath} ({width} × {height}).");
            }

            Texture relief = ContentUtil.ImportTexture(ReliefNormalPath, 8192, false, false);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ReliefNormalPath);
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }

            return relief;
        }

        /// <summary>The relief heights (<see cref="ReliefHeightPath"/>), from the same bicubic field the contact model uses; baked when missing.</summary>
        static Texture BakeReliefHeights(double radius)
        {
            if (!File.Exists(ReliefHeightPath))
            {
                if (!File.Exists(Ldem16Path))
                {
                    Debug.LogWarning($"[LunarSurfaceBuilder] {Ldem16Path} is missing (Git LFS?): no relief height map.");
                    return null;
                }

                HeightGrid grid = new HeightGridDecoder().Decode(File.ReadAllBytes(Ldem16Path), radius);
                var heights = new ushort[ReliefWidth * ReliefHeight];
                Parallel.For(0, ReliefHeight, row =>
                {
                    // PNG rows run north to south; the texture's v = 1 at the north pole (Unity flips on import).
                    double latitude = (90.0 - (row + 0.5) * 180.0 / ReliefHeight) * System.Math.PI / 180.0;
                    for (int column = 0; column < ReliefWidth; column++)
                    {
                        double longitude = (-180.0 + (column + 0.5) * 360.0 / ReliefWidth) * System.Math.PI / 180.0;
                        double h = (grid.Sample(latitude, longitude).Height - ReliefFloor) / ReliefSpan;
                        heights[row * ReliefWidth + column] = (ushort)System.Math.Max(0, System.Math.Min(65535, System.Math.Round(h * 65535.0)));
                    }
                });

                // Big-endian samples, as PNG stores them.
                var bytes = new byte[heights.Length * 2];
                for (int i = 0; i < heights.Length; i++)
                {
                    bytes[2 * i] = (byte)(heights[i] >> 8);
                    bytes[2 * i + 1] = (byte)(heights[i] & 0xff);
                }

                File.WriteAllBytes(ReliefHeightPath, Png16.Encode(bytes, ReliefWidth, ReliefHeight));
                AssetDatabase.ImportAsset(ReliefHeightPath);
                Debug.Log($"[LunarSurfaceBuilder] Baked {ReliefHeightPath} ({ReliefWidth} × {ReliefHeight}, 16-bit).");
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(ReliefHeightPath);
            TextureImporterPlatformSettings platform = importer.GetDefaultPlatformTextureSettings();
            if (importer.sRGBTexture || importer.maxTextureSize != 8192 || platform.format != TextureImporterFormat.R16
                || importer.npotScale != TextureImporterNPOTScale.None || importer.wrapModeV != TextureWrapMode.Clamp)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 8192;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                platform.format = TextureImporterFormat.R16;
                platform.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SetPlatformTextureSettings(platform);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture>(ReliefHeightPath);
        }

        static byte Encode(double n) => (byte)System.Math.Max(0, System.Math.Min(255, System.Math.Round((0.5 + 0.5 * n) * 255.0)));
    }
}
