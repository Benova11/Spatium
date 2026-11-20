using System.IO;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// The hall's generated textures (deterministic, written as PNGs next to its materials): the concrete floor with its 1 m
    /// grid and 10 m lines (UX spec §2.2), and the ribbed wall cladding. Editor-only.
    /// </summary>
    static class HallTextures
    {
        /// <summary>Metres one floor texture tile covers (a 10 m grid square).</summary>
        public const float FloorTileMetres = 10f;

        /// <summary>Metres one cladding texture tile covers.</summary>
        public const float CladdingTileMetres = 2f;

        public static Texture2D Floor(string path)
        {
            const int size = 1024;
            return Write(path, size, (x, y) =>
            {
                float concrete = 0.5f + 0.05f * (Noise(x, y, 128, size, 1) - 0.5f) + 0.035f * (Noise(x, y, 8, size, 2) - 0.5f)
                                 + 0.02f * (Noise(x, y, 2, size, 3) - 0.5f);
                float metre = size / FloorTileMetres;
                float mx = Mathf.Repeat(x, metre), my = Mathf.Repeat(y, metre);
                bool metreLine = mx < 2f || my < 2f;
                bool tenLine = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                float shade = tenLine ? 0.55f : metreLine ? 0.8f : 1f;
                float v = concrete * shade;
                return new Color(v, v * 0.995f, v * 0.985f, 1f);
            });
        }

        public static Texture2D Cladding(string path)
        {
            const int size = 512;
            float rib = size / (CladdingTileMetres / 0.5f);
            return Write(path, size, (x, y) =>
            {
                float t = Mathf.Repeat(x, rib) / rib;
                // A trapezoidal sheet profile: flat crown, sloped flanks catching less light, flat valley.
                float profile = t < 0.35f ? 1f : t < 0.45f ? Mathf.Lerp(1f, 0.72f, (t - 0.35f) / 0.1f) : t < 0.9f ? 0.86f : Mathf.Lerp(0.86f, 1f, (t - 0.9f) / 0.1f);
                float grime = 0.94f + 0.06f * Noise(x, y, 32, size, 4);
                float v = profile * grime;
                return new Color(v, v, v, 1f);
            });
        }

        /// <summary>
        /// The open roof's sky (a sphere's v runs 0 at the nadir to 1 at the zenith): a warm haze below the horizon, a pale
        /// horizon, a clear blue zenith.
        /// </summary>
        public static Texture2D SkyGradient(string path)
        {
            const int size = 64;
            var ground = new Color(0.36f, 0.34f, 0.31f);
            var horizon = new Color(0.86f, 0.89f, 0.93f);
            var zenith = new Color(0.30f, 0.47f, 0.78f);
            return Write(path, size, (x, y) =>
            {
                float v = (y + 0.5f) / size;
                return v < 0.5f ? Color.Lerp(ground, horizon, Mathf.Pow(v / 0.5f, 6f))
                    : Color.Lerp(horizon, zenith, Mathf.Pow((v - 0.5f) / 0.5f, 0.6f));
            });
        }

        static Texture2D Write(string path, int size, System.Func<int, int, Color> pixel)
        {
            if (!File.Exists(path) || Content.ContentUtil.Force)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        pixels[y * size + x] = pixel(x, y);
                    }
                }

                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.anisoLevel != 16 || importer.wrapMode != TextureWrapMode.Repeat || !importer.mipmapEnabled)
            {
                importer.anisoLevel = 16;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Smooth value noise in 0..1 on cells of <paramref name="cell"/> pixels, tiling every <paramref name="size"/> pixels.</summary>
        static float Noise(int px, int py, int cell, int size, int seed)
        {
            int period = size / cell;
            float x = (float)px / cell, y = (float)py / cell;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0 % period, y0 % period, seed), b = Hash((x0 + 1) % period, y0 % period, seed);
            float c = Hash(x0 % period, (y0 + 1) % period, seed), d = Hash((x0 + 1) % period, (y0 + 1) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2246822519u);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
