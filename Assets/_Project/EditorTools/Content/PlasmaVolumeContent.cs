using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The entry plasma's generated volumes (Sprint 5 T10; Spatium/FX/Plasma ray-marches them): the shock layer's proxy (a sphere round the
    /// cap), the wake's proxy (a capped unit cylinder the shader shapes into its cone and stretches to the wake's length) and the
    /// turbulence the wake is advected through (a tileable 3-D gradient-noise texture, R coarse, G finer, from an integer hash — no
    /// engine random). Rewritten each content build.
    /// </summary>
    static class PlasmaVolumeContent
    {
        /// <summary>The shock proxy's sphere, in vehicle radii: its centre on the axis downstream of the stagnation point, its radius.</summary>
        public const float SphereCentre = 0.45f, SphereRadius = 1.9f;

        /// <summary>The wake proxy's cone in vehicle radii: radius at its start, widening per radius downstream, its start.</summary>
        public const float ConeA = 1.45f, ConeB = 0.035f, ConeStart = 0.15f;

        const int NoiseSize = 64;

        /// <summary>A UV sphere circumscribing the analytic one (its faces lie outside it), object units.</summary>
        public static Mesh ShockProxy(float radius)
        {
            const int around = 24, along = 14;
            float r = SphereRadius * radius / Mathf.Cos(Mathf.PI / along);
            var centre = new Vector3(0f, SphereCentre * radius, 0f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j <= along; j++)
            {
                float phi = Mathf.PI * j / along;
                for (int i = 0; i <= around; i++)
                {
                    float a = 2f * Mathf.PI * i / around;
                    // y rises with the ring (as the cylinder's): the faces wind outward, so culling front faces leaves the far side.
                    vertices.Add(centre + r * new Vector3(Mathf.Sin(phi) * Mathf.Cos(a), -Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(a)) / Mathf.Cos(Mathf.PI / around));
                }
            }

            Grid(triangles, around, along);
            return Finish(vertices, triangles, new Bounds(centre, Vector3.one * (2.2f * r)));
        }

        /// <summary>
        /// A capped cylinder, radius 1 (circumscribing), y 0…1: the shader maps y to the wake's start…end and the radius to the cone's.
        /// Its bounds hold the longest wake at the smallest vehicle scale the view draws.
        /// </summary>
        public static Mesh WakeProxy(float radius, float maxLength)
        {
            const int around = 24;
            float k = 1f / Mathf.Cos(Mathf.PI / around);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j <= 1; j++)
            {
                for (int i = 0; i <= around; i++)
                {
                    float a = 2f * Mathf.PI * i / around;
                    vertices.Add(new Vector3(k * Mathf.Cos(a), j, k * Mathf.Sin(a)));
                }
            }

            Grid(triangles, around, 1);
            // The caps: a fan at each end (the shader culls front faces, so both must close the volume).
            for (int end = 0; end <= 1; end++)
            {
                int centre = vertices.Count;
                vertices.Add(new Vector3(0f, end, 0f));
                int ring = end * (around + 1);
                for (int i = 0; i < around; i++)
                {
                    if (end == 0)
                    {
                        triangles.Add(centre);
                        triangles.Add(ring + i);
                        triangles.Add(ring + i + 1);
                    }
                    else
                    {
                        triangles.Add(centre);
                        triangles.Add(ring + i + 1);
                        triangles.Add(ring + i);
                    }
                }
            }

            float farRadius = (ConeA * radius + ConeB * maxLength) * k;
            return Finish(vertices, triangles, new Bounds(new Vector3(0f, 0.5f * maxLength, 0f), new Vector3(2.2f * farRadius, maxLength + 2f * radius, 2.2f * farRadius)));
        }

        /// <summary>The turbulence texture (64³, tileable, mipmapped): R four octaves of gradient noise from 4 cells, G three from 8.</summary>
        public static Texture3D Noise(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            if (texture == null || texture.width != NoiseSize)
            {
                if (texture != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                texture = new Texture3D(NoiseSize, NoiseSize, NoiseSize, TextureFormat.RGBA32, true);
                AssetDatabase.CreateAsset(texture, path);
            }

            float[] coarse = Fbm(4, 4, 11u);
            float[] fine = Fbm(8, 3, 23u);
            Normalise(coarse);
            Normalise(fine);
            var pixels = new Color32[coarse.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32((byte)Mathf.RoundToInt(255f * coarse[i]), (byte)Mathf.RoundToInt(255f * fine[i]), 128, 255);
            }

            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.Apply(true);
            EditorUtility.SetDirty(texture);
            return texture;
        }

        static float[] Fbm(int basePeriod, int octaves, uint seed)
        {
            var values = new float[NoiseSize * NoiseSize * NoiseSize];
            float amplitude = 1f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++, period *= 2, amplitude *= 0.5f)
            {
                float cell = NoiseSize / (float)period;
                for (int z = 0; z < NoiseSize; z++)
                {
                    for (int y = 0; y < NoiseSize; y++)
                    {
                        for (int x = 0; x < NoiseSize; x++)
                        {
                            values[(z * NoiseSize + y) * NoiseSize + x] += amplitude * Gradient(x / cell, y / cell, z / cell, period, seed + (uint)o * 101u);
                        }
                    }
                }
            }

            return values;
        }

        /// <summary>Tileable Perlin gradient noise at (x, y, z) in cells, period <paramref name="period"/> cells.</summary>
        static float Gradient(float x, float y, float z, int period, uint seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            float result = 0f;
            for (int c = 0; c < 8; c++)
            {
                int dx = c & 1, dy = (c >> 1) & 1, dz = (c >> 2) & 1;
                uint h = Hash((uint)((x0 + dx) % period), (uint)((y0 + dy) % period), (uint)((z0 + dz) % period), seed);
                // One of the 12 edge directions of a cube.
                float gx, gy, gz;
                switch (h % 12u)
                {
                    case 0: gx = 1; gy = 1; gz = 0; break;
                    case 1: gx = -1; gy = 1; gz = 0; break;
                    case 2: gx = 1; gy = -1; gz = 0; break;
                    case 3: gx = -1; gy = -1; gz = 0; break;
                    case 4: gx = 1; gy = 0; gz = 1; break;
                    case 5: gx = -1; gy = 0; gz = 1; break;
                    case 6: gx = 1; gy = 0; gz = -1; break;
                    case 7: gx = -1; gy = 0; gz = -1; break;
                    case 8: gx = 0; gy = 1; gz = 1; break;
                    case 9: gx = 0; gy = -1; gz = 1; break;
                    case 10: gx = 0; gy = 1; gz = -1; break;
                    default: gx = 0; gy = -1; gz = -1; break;
                }

                float dot = gx * (fx - dx) + gy * (fy - dy) + gz * (fz - dz);
                result += dot * (dx == 1 ? u : 1f - u) * (dy == 1 ? v : 1f - v) * (dz == 1 ? w : 1f - w);
            }

            return result;
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static uint Hash(uint x, uint y, uint z, uint seed)
        {
            uint h = x * 73856093u ^ y * 19349663u ^ z * 83492791u ^ seed * 2654435761u;
            h ^= h >> 16;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return h;
        }

        static void Normalise(float[] values)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float v in values)
            {
                lo = Mathf.Min(lo, v);
                hi = Mathf.Max(hi, v);
            }

            float span = Mathf.Max(1e-6f, hi - lo);
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (values[i] - lo) / span;
            }
        }

        static void Grid(List<int> triangles, int around, int along)
        {
            for (int j = 0; j < along; j++)
            {
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + around + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }
        }

        static Mesh Finish(List<Vector3> vertices, List<int> triangles, Bounds bounds)
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
