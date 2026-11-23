using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The sea's short waves (Sprint 5 T10), generated: a tileable field of a few hundred wind waves on the tile's lattice (each a whole
    /// number of cycles across it), from a quarter of the tile down to four texels, their slopes on an equal-slope-variance-per-octave
    /// spectrum (the k⁻⁴ height spectrum of a saturated wind sea) spread about the wind (+X). Stored for LEAN filtering so distance
    /// turns the ripples into roughness instead of shimmer: R, G the slope (d/dx, d/dy per unit of the field's own slope scale), B the
    /// squared slope (its mips' excess over R² + G² is the slope variance they filtered away), A a crest-aligned patch field
    /// (whitecaps and their streaks are placed with it). Half floats, mipmapped, wrapping. Deterministic (integer hash).
    /// </summary>
    static class OceanDetailContent
    {
        const int Size = 256;
        const int Waves = 260;

        public static Texture2D Build(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null || texture.width != Size || texture.format != TextureFormat.RGBAHalf)
            {
                if (texture != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, true, true);
                AssetDatabase.CreateAsset(texture, path);
            }

            // The waves: lattice vectors (kx, ky) in cycles per tile, log-uniform in length from 4 to Size/4 cycles.
            var kx = new float[Waves];
            var ky = new float[Waves];
            var amp = new float[Waves];
            var phase = new float[Waves];
            float slopeSum = 0f;
            for (int i = 0; i < Waves; i++)
            {
                float u = (i + Hash01(i, 1)) / Waves;
                float cycles = 4f * Mathf.Pow(Size / 4f / 4f, u);
                // Mostly with the wind, some across and against it (short waves are broadly spread).
                float spread = (Hash01(i, 2) - 0.5f) * Mathf.PI * (Hash01(i, 3) < 0.75f ? 0.9f : 2f);
                int x = Mathf.RoundToInt(cycles * Mathf.Cos(spread)), y = Mathf.RoundToInt(cycles * Mathf.Sin(spread));
                if (x == 0 && y == 0)
                {
                    x = 4;
                }

                kx[i] = x;
                ky[i] = y;
                // Equal slope variance per octave: with log-uniform sampling every wave carries the same slope amplitude, scattered.
                amp[i] = 0.6f + 0.8f * Hash01(i, 4);
                phase[i] = 2f * Mathf.PI * Hash01(i, 5);
                slopeSum += 0.5f * amp[i] * amp[i];
            }

            // Normalise: the field's total slope variance is 1 (the shader scales it by the sea's own).
            float norm = 1f / Mathf.Sqrt(Mathf.Max(1e-6f, slopeSum));
            var pixels = new Color[Size * Size];
            var patch = new float[Size * Size];
            float lo = float.MaxValue, hi = float.MinValue;
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float fx = px / (float)Size, fy = py / (float)Size;
                    float sx = 0f, sy = 0f;
                    for (int i = 0; i < Waves; i++)
                    {
                        float theta = 2f * Mathf.PI * (kx[i] * fx + ky[i] * fy) + phase[i];
                        float k = Mathf.Sqrt(kx[i] * kx[i] + ky[i] * ky[i]);
                        float c = Mathf.Cos(theta) * amp[i] * norm / k;
                        sx += kx[i] * c;
                        sy += ky[i] * c;
                    }

                    // Patches: a few long-crested waves near the wind's direction, their crests elongated across it.
                    float a = 0f;
                    for (int j = 0; j < 9; j++)
                    {
                        float ax = 2f + j % 3, ay = j / 3 - 1f;
                        a += Mathf.Sin(2f * Mathf.PI * (ax * fx + ay * fy) + 6.283f * Hash01(j, 9));
                    }

                    a += 0.6f * Mathf.Sin(2f * Mathf.PI * (7f * fx + 3f * fy) + 1.3f) + 0.4f * Mathf.Sin(2f * Mathf.PI * (11f * fx - 5f * fy) + 0.4f);
                    patch[py * Size + px] = a;
                    lo = Mathf.Min(lo, a);
                    hi = Mathf.Max(hi, a);
                    pixels[py * Size + px] = new Color(sx, sy, sx * sx + sy * sy, 0f);
                }
            }

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i].a = (patch[i] - lo) / Mathf.Max(1e-6f, hi - lo);
            }

            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            texture.Apply(true);
            EditorUtility.SetDirty(texture);
            return texture;
        }

        static float Hash01(int index, int salt)
        {
            uint h = (uint)index * 2891336453u + (uint)salt * 747796405u + 12345u;
            h ^= h >> 16;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return h / 4294967296f;
        }
    }
}
