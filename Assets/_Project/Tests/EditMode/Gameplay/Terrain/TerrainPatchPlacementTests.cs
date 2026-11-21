using System;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Terrain;

namespace Spatium.Tests.EditMode.Gameplay.Terrain
{
    /// <summary>
    /// Terrain patch placement (Sprint 4 T7): the rendered ground is the Core ground. Every grid vertex sits at radius
    /// R + h(φ, λ) of the same height field the contact model reads; between vertices the flat triangles stay within the
    /// curvature bound |h''|·L²/8 + L²/(8R) of the surface; and neighbouring patches meet — the vertices of a coarse patch's edge
    /// coincide with every other vertex of a finer neighbour's, and the edges of two cube faces with each other. The relief is a
    /// synthetic field whose curvature is known: a 1° global grid and a 1/256° tile with 20 m waves of 1 km wavelength (slopes to
    /// 7°, rougher than the mare at that scale).
    /// </summary>
    public sealed class TerrainPatchPlacementTests
    {
        const double Radius = 1.7374e6;
        const double Degree = Math.PI / 180.0;
        static readonly TerrainMeshShape Shape = new TerrainMeshShape(32, 0.3, 8192.0, 0.0, 1.2, 0.0);

        static BodyHeightField s_field;

        /// <summary>Global relief (2 km, a few cycles round the body) and a fine tile at the landing region (1 km waves, 20 m).</summary>
        static BodyHeightField Field()
        {
            if (s_field != null)
            {
                return s_field;
            }

            var global = new HeightGridLayout(360, 180, 89.5 * Degree, -179.5 * Degree, -1.0 * Degree, 1.0 * Degree);
            var samples = new short[360 * 180];
            for (int r = 0; r < 180; r++)
            {
                for (int c = 0; c < 360; c++)
                {
                    double lat = (89.5 - r) * Degree, lon = (-179.5 + c) * Degree;
                    samples[r * 360 + c] = (short)Math.Round((2000.0 * Math.Sin(2 * lat) * Math.Cos(3 * lon) - 1900.0) / 0.5);
                }
            }

            // 2° × 2° at 1/256° (118 m) round 0.7° N, 23.5° E.
            const int n = 512;
            double step = 1.0 / 256.0 * Degree;
            var tile = new HeightGridLayout(n, n, 1.7 * Degree, 22.5 * Degree, -step, step);
            var fine = new short[n * n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    double lat = 1.7 * Degree - r * step, lon = 22.5 * Degree + c * step;
                    double coarse = 2000.0 * Math.Sin(2 * lat) * Math.Cos(3 * lon) - 1900.0;
                    double x = lon * Radius, y = lat * Radius;
                    fine[r * n + c] = (short)Math.Round((coarse + 20.0 * Math.Sin(2 * Math.PI * x / 1000.0) * Math.Cos(2 * Math.PI * y / 1300.0)) / 0.5);
                }
            }

            s_field = new BodyHeightField(new HeightGrid(global, samples, 0.5, 0.0), new[] { new HeightGrid(tile, fine, 0.5, 0.0) }, 16);
            return s_field;
        }

        /// <summary>The patch of <paramref name="level"/> on face 0 (centred on longitude 0) that holds latitude/longitude (deg).</summary>
        static TerrainPatchKey KeyAt(int level, double latitudeDeg, double longitudeDeg)
        {
            double s = longitudeDeg / 45.0;
            double t = Math.Atan(Math.Tan(latitudeDeg * Degree) / Math.Cos(longitudeDeg * Degree)) / (Math.PI / 4.0);
            int cells = 1 << level;
            return new TerrainPatchKey(0, level, (int)Math.Floor((s + 1) / 2 * cells), (int)Math.Floor((t + 1) / 2 * cells));
        }

        static TerrainPatchData Build(TerrainPatchKey key)
        {
            var patch = new TerrainPatchData(Shape.VertexCount) { Key = key, Field = Field(), Radius = Radius };
            new HeightFieldPatchBuilder().Build(patch, Shape);
            Assert.That(patch.Failed, Is.False);
            return patch;
        }

        /// <summary>A grid vertex's body-fixed position, m: the patch centre plus the vertex (stored in scene axis order).</summary>
        static Vector3d Vertex(TerrainPatchData patch, int i, int j) => patch.Centre + SceneSpace.ToCore(patch.Positions[j * (Shape.Resolution + 1) + i]);

        static double GroundRadius(Vector3d direction)
        {
            HeightFieldPatchBuilder.ToLatLon(direction.Normalized, out double lat, out double lon);
            return Radius + Field().Sample(lat, lon).Height;
        }

        [Test]
        public void Grid_vertices_lie_on_the_core_ground()
        {
            foreach (int level in new[] { 6, 10, 14 })
            {
                TerrainPatchData patch = Build(KeyAt(level, 0.7, 23.5));
                double worst = 0;
                for (int j = 0; j <= Shape.Resolution; j += 4)
                {
                    for (int i = 0; i <= Shape.Resolution; i += 4)
                    {
                        Vector3d p = Vertex(patch, i, j);
                        worst = Math.Max(worst, Math.Abs(p.Magnitude - GroundRadius(p)));
                    }
                }

                // Float storage of an offset from the patch centre: a few ulps of the patch size.
                Assert.That(worst, Is.LessThan(Math.Max(1e-3, 3e-7 * Radius / (1 << level))), $"level {level}");
            }
        }

        [Test]
        public void Between_vertices_the_mesh_stays_within_the_curvature_bound_of_the_ground()
        {
            // The deepest level drawn (TerrainSettings, 5.2 m cells) over the fine tile: |h''| ≤ 20·(2π/1000)² + 20·(2π/1300)² per m.
            TerrainPatchData patch = Build(KeyAt(14, 0.7, 23.5));
            double curvature = 20.0 * Math.Pow(2 * Math.PI / 1000.0, 2) + 20.0 * Math.Pow(2 * Math.PI / 1300.0, 2);
            double worst = 0, cell = 0;
            for (int j = 0; j < Shape.Resolution; j++)
            {
                for (int i = 0; i < Shape.Resolution; i++)
                {
                    // The cell's two triangles share the diagonal from (i + 1, j) to (i, j + 1); its middle is the cell's centre.
                    Vector3d b = Vertex(patch, i + 1, j), c = Vertex(patch, i, j + 1);
                    Vector3d middle = 0.5 * (b + c);
                    worst = Math.Max(worst, Math.Abs(middle.Magnitude - GroundRadius(middle)));
                    cell = Math.Max(cell, (b - c).Magnitude);
                }
            }

            double bound = (curvature + 1.0 / Radius) * cell * cell / 8.0 + 1e-3;
            Assert.That(worst, Is.LessThan(bound), $"mesh-to-ground at a cell's centre, cell diagonal {cell:F2} m");
            Assert.That(worst, Is.LessThan(0.01), "within a centimetre at the deepest level");
        }

        [Test]
        public void A_coarse_edge_meets_every_other_vertex_of_a_finer_neighbour()
        {
            // Level 11 and, east of it (s grows), the level-12 child of its eastern neighbour that shares the lower half of the edge.
            TerrainPatchKey coarse = KeyAt(11, 0.7, 23.5);
            var fine = new TerrainPatchKey(0, 12, 2 * (coarse.X + 1), 2 * coarse.Y);
            TerrainPatchData a = Build(coarse), b = Build(fine);
            int n = Shape.Resolution;
            for (int k = 0; k <= n / 2; k++)
            {
                Vector3d onCoarse = Vertex(a, n, k);
                Vector3d onFine = Vertex(b, 0, 2 * k);
                Assert.That((onCoarse - onFine).Magnitude, Is.LessThan(2e-3), $"edge vertex {k}");
            }
        }

        [Test]
        public void Patches_on_two_cube_faces_share_their_edge()
        {
            // Face 0's east edge (s = 1) is face 2's west edge (s = −1); t runs the same way on both.
            TerrainPatchData a = Build(new TerrainPatchKey(0, 4, 15, 7));
            TerrainPatchData b = Build(new TerrainPatchKey(2, 4, 0, 7));
            int n = Shape.Resolution;
            for (int k = 0; k <= n; k += 4)
            {
                Assert.That((Vertex(a, n, k) - Vertex(b, 0, k)).Magnitude, Is.LessThan(0.5), $"edge vertex {k} (170 km patches, float offsets)");
            }
        }
    }
}
