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
            ("_ShadowFloor", 0.06f), ("_RegolithSmoothness", 0.08f),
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
            Texture albedo = ContentUtil.ImportTexture(AlbedoPath, 8192, true, false);

            SkyPlanetProfile moonSky = moon.SkyProfile;
            Material sky = moonSky.PlanetMaterial;
            if (relief != null)
            {
                sky.SetTexture("_SurfaceNormal", relief);
                sky.SetFloat("_HasSurfaceNormal", 1f);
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

            ContentUtil.Write(moonSky, ("_surfaceMaterial", regolith), ("_geometricAlbedo", MoonGeometricAlbedo));
            ContentUtil.Write(earth.SkyProfile, ("_geometricAlbedo", EarthGeometricAlbedo));
            // The Earth's sky draws the Moon as its companion: the same calibration (its own ground keeps its look).
            earth.SkyProfile.PlanetMaterial.SetFloat("_SkyRadianceCalibration", SkyRadianceCalibration);
            EditorUtility.SetDirty(earth.SkyProfile.PlanetMaterial);
            ContentUtil.Write(moon, ("_lowestGround", MoonLowestGround));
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

        static byte Encode(double n) => (byte)System.Math.Max(0, System.Math.Min(255, System.Math.Round((0.5 + 0.5 * n) * 255.0)));
    }
}
