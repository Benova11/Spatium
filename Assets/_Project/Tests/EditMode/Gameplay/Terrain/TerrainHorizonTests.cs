using System;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Terrain;

namespace Spatium.Tests.EditMode.Gameplay.Terrain
{
    /// <summary>
    /// The terrain's self-shadow (Sprint 4 T7c): the horizon a patch bakes toward the Sun, against the analytic answer for a
    /// 3 km cliff on flat ground — a vertex 0.5° (15.16 km) west of it sees the cliff's top at tan e = (3000 − d²/2R)/d, within
    /// what the bicubic interpolation of the cliff's edge allows.
    /// </summary>
    public sealed class TerrainHorizonTests
    {
        const double Radius = 1.7374e6;
        const double Degree = Math.PI / 180.0;
        static readonly TerrainMeshShape Shape = new TerrainMeshShape(32, 0.3, 8192.0, 60000.0, 1.1, 2.5 * Degree);

        /// <summary>Flat at 0 m, with a 3 km plateau east of longitude 0.5° (a 1/64° tile over ±3°).</summary>
        static BodyHeightField Cliff()
        {
            var global = new HeightGridLayout(360, 180, 89.5 * Degree, -179.5 * Degree, -1.0 * Degree, 1.0 * Degree);
            const int n = 384;
            double step = 1.0 / 64.0 * Degree;
            var tile = new HeightGridLayout(n, n, 3.0 * Degree, -3.0 * Degree, -step, step);
            var samples = new short[n * n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    double lon = -3.0 + c / 64.0;
                    samples[r * n + c] = (short)(lon >= 0.5 ? 6000 : 0);
                }
            }

            return new BodyHeightField(new HeightGrid(global, new short[360 * 180], 0.5, 0.0), new[] { new HeightGrid(tile, samples, 0.5, 0.0) }, 8);
        }

        static Vector3d Direction(double latitudeDeg, double longitudeDeg)
        {
            double lat = latitudeDeg * Degree, lon = longitudeDeg * Degree;
            return new Vector3d(Math.Cos(lat) * Math.Cos(lon), Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat));
        }

        /// <summary>The direction to a Sun on the parallel's east (or west) at <paramref name="elevationDeg"/> above the horizon.</summary>
        static Vector3d Sun(Vector3d at, double elevationDeg, bool east)
        {
            Vector3d eastward = Vector3d.Cross(Vector3d.UnitZ, at).Normalized * (east ? 1.0 : -1.0);
            return (at * Math.Sin(elevationDeg * Degree) + eastward * Math.Cos(elevationDeg * Degree)).Normalized;
        }

        static double Sine(double tan) => tan / Math.Sqrt(1.0 + tan * tan);

        [Test]
        public void A_cliff_toward_the_Sun_rises_to_its_analytic_horizon_and_one_behind_it_does_not()
        {
            BodyHeightField field = Cliff();
            Vector3d at = Direction(0.0, 0.0);
            // The bicubic interpolant smooths the cliff's edge over a cell (474 m) and may overshoot its height by at most
            // CatmullRom.OvershootFactor: the horizon lies between the sharp cliff seen from half a cell farther and the
            // overshoot's top at the edge.
            double d = 0.5 * Degree * Radius, cell = Radius * Degree / 64.0;
            double lowest = Sine((3000.0 - (d + 0.5 * cell) * (d + 0.5 * cell) / (2.0 * Radius)) / (d + 0.5 * cell));
            double highest = Sine((3000.0 * (1.0 + CatmullRom.OvershootFactor) - (d - 0.5 * cell) * (d - 0.5 * cell) / (2.0 * Radius)) / (d - 0.5 * cell));

            double low = HeightFieldPatchBuilder.HorizonSine(field, Radius, at, Sun(at, 5.0, true), 5.0, 3000.0, Shape);
            Assert.That(low, Is.InRange(lowest, highest), "a 5° Sun behind the cliff: the cliff's top is the horizon");
            Assert.That(Math.Sin(5.0 * Degree), Is.LessThan(low), "so the Sun is hidden");

            // A high Sun cannot be hidden: the march may stop early, but what it bakes stays below the Sun.
            double high = HeightFieldPatchBuilder.HorizonSine(field, Radius, at, Sun(at, 20.0, true), 5.0, 3000.0, Shape);
            Assert.That(high, Is.LessThan(Math.Sin(20.0 * Degree)));

            // The cliff behind the vertex (Sun in the west over flat ground): nothing rises toward the Sun.
            double away = HeightFieldPatchBuilder.HorizonSine(field, Radius, at, Sun(at, 5.0, false), 5.0, 3000.0, Shape);
            Assert.That(away, Is.LessThan(0.001));
        }
    }
}
