using System;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Random;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Terrain
{
    /// <summary>The bicubic height grid (brief §E) against polynomials, continuity, wrap/pole continuation and band bounds.</summary>
    public sealed class HeightGridTests
    {
        const double Scale = 0.5;
        const double Step = 1e-4; // rad: 174 m on the Moon

        static HeightGrid Grid(int columns, int rows, Func<int, int, int> dn, double firstLatitude = 0.0, double firstLongitude = 0.0, double step = Step)
        {
            var samples = new short[columns * rows];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    samples[r * columns + c] = checked((short)dn(r, c));
                }
            }

            return new HeightGrid(new HeightGridLayout(columns, rows, firstLatitude, firstLongitude, -step, step), samples, Scale, 10.0);
        }

        /// <summary>DN = r² + 2rc − 3c² + 5r − 7c + 11: a quadratic in (row, column), hence in (latitude, longitude).</summary>
        static int Quadratic(int r, int c) => r * r + 2 * r * c - 3 * c * c + 5 * r - 7 * c + 11;

        [Test]
        public void Reproduces_a_plane_and_a_quadratic_with_their_gradients_exactly()
        {
            HeightGrid plane = Grid(20, 20, (r, c) => 3 * r - 2 * c + 100);
            HeightGrid quadratic = Grid(20, 20, Quadratic);
            var random = new Pcg32(7, 1);
            for (int i = 0; i < 200; i++)
            {
                double u = 1 + 16 * random.NextDouble(), v = 1 + 16 * random.NextDouble();
                double lat = -v * Step, lon = u * Step;

                HeightSample p = plane.Sample(lat, lon);
                Assert.That(p.Height, Is.EqualTo(10 + Scale * (3 * v - 2 * u + 100)).Within(1e-9));
                Assert.That(p.DLatitude, Is.EqualTo(Scale * 3 / -Step).Within(1e-6));
                Assert.That(p.DLongitude, Is.EqualTo(Scale * -2 / Step).Within(1e-6));

                HeightSample q = quadratic.Sample(lat, lon);
                double dn = v * v + 2 * v * u - 3 * u * u + 5 * v - 7 * u + 11;
                Assert.That(q.Height, Is.EqualTo(10 + Scale * dn).Within(1e-8));
                Assert.That(q.DLatitude, Is.EqualTo(Scale * (2 * v + 2 * u + 5) / -Step).Within(1e-3), "∂h/∂φ");
                Assert.That(q.DLongitude, Is.EqualTo(Scale * (2 * v - 6 * u - 7) / Step).Within(1e-3), "∂h/∂λ");
            }
        }

        [Test]
        public void Is_C1_across_cell_borders_where_bilinear_would_kink()
        {
            var random = new Pcg32(11, 3);
            HeightGrid grid = Grid(16, 16, (r, c) => (int)(random.NextDouble() * 4000) - 2000);
            const double epsilon = 1e-9; // cells
            double worst = 0;
            for (int k = 2; k < 14; k++)
            {
                for (int j = 0; j < 10; j++)
                {
                    double v = 2 + 11 * random.NextDouble();
                    // Across a column border (u = k) and a row border (v = k).
                    HeightSample west = grid.Sample(-v * Step, (k - epsilon) * Step), east = grid.Sample(-v * Step, (k + epsilon) * Step);
                    HeightSample north = grid.Sample(-(k - epsilon) * Step, v * Step), south = grid.Sample(-(k + epsilon) * Step, v * Step);
                    worst = System.Math.Max(worst, System.Math.Abs(east.DLongitude - west.DLongitude) * Step);
                    worst = System.Math.Max(worst, System.Math.Abs(south.DLatitude - north.DLatitude) * Step);
                    worst = System.Math.Max(worst, System.Math.Abs(east.DLatitude - west.DLatitude) * Step);
                }
            }

            // m per cell; with 118 m cells this is < 1e-7 per metre (brief §E: < 1e-6). A kink would be hundreds of metres per cell.
            TestContext.WriteLine($"largest gradient jump across a border: {worst:E3} m/cell");
            Assert.That(worst, Is.LessThan(1e-4));
        }

        static HeightGrid Global(int columns, int rows, Func<int, int, int> dn)
        {
            double step = 2 * System.Math.PI / columns;
            return Grid(columns, rows, dn, 0.5 * System.Math.PI - 0.5 * step, 0.5 * step, step);
        }

        [Test]
        public void A_global_grid_wraps_at_180_degrees_and_continues_across_the_poles()
        {
            var random = new Pcg32(5, 9);
            HeightGrid grid = Global(32, 16, (r, c) => (int)(random.NextDouble() * 2000));
            Assert.That(grid.Layout.WrapsLongitude && grid.Layout.SpansPoles, Is.True);

            // ±180°: the same place under both names, and continuous through it.
            for (int i = 0; i < 20; i++)
            {
                double lat = (random.NextDouble() - 0.5) * 3.0;
                HeightSample a = grid.Sample(lat, System.Math.PI - 1e-9), b = grid.Sample(lat, -System.Math.PI + 1e-9);
                Assert.That(b.Height, Is.EqualTo(a.Height).Within(1e-4));
                Assert.That(b.DLongitude, Is.EqualTo(a.DLongitude).Within(1e-3));
                Assert.That(grid.Sample(lat, 0.3).Height, Is.EqualTo(grid.Sample(lat, 0.3 + 2 * System.Math.PI).Height).Within(1e-6));
            }

            // Poles: one value whichever meridian reaches it, and continuous along a meridian through it.
            for (int i = 0; i < 20; i++)
            {
                double lon = (random.NextDouble() - 0.5) * 2 * System.Math.PI;
                double opposite = MathD.WrapPi(lon + System.Math.PI);
                foreach (double pole in new[] { 0.5 * System.Math.PI, -0.5 * System.Math.PI })
                {
                    double h = grid.Sample(pole, lon).Height;
                    Assert.That(double.IsFinite(h), Is.True);
                    Assert.That(grid.Sample(pole, opposite).Height, Is.EqualTo(h).Within(1e-6), "the pole from the opposite meridian");
                    double near = pole - System.Math.Sign(pole) * 1e-7;
                    Assert.That(grid.Sample(near, lon).Height, Is.EqualTo(h).Within(1e-2), "approaching the pole");
                }
            }
        }

        [Test]
        public void The_band_maximum_bounds_the_surface_in_the_band_and_ignores_peaks_outside_it()
        {
            var random = new Pcg32(3, 4);
            // Rolling ground with one 3 km peak at row 30.
            HeightGrid grid = Global(64, 40, (r, c) => r == 30 && c == 10 ? 6000 : (int)(200 * random.NextDouble()));
            double step = 2 * System.Math.PI / 64;
            double LatitudeOf(double row) => 0.5 * System.Math.PI - (row + 0.5) * step;

            double bandMax = grid.MaxHeightInBand(LatitudeOf(5), LatitudeOf(20));
            double sampled = double.NegativeInfinity;
            for (int i = 0; i < 20000; i++)
            {
                double lat = LatitudeOf(5 + 15 * random.NextDouble());
                double lon = (random.NextDouble() - 0.5) * 2 * System.Math.PI;
                sampled = System.Math.Max(sampled, grid.Sample(lat, lon).Height);
            }

            Assert.That(bandMax, Is.GreaterThanOrEqualTo(sampled), "an upper bound");
            Assert.That(bandMax, Is.LessThan(10 + Scale * 200 * (1 + CatmullRom.OvershootFactor) + 1e-9), "the peak outside the band is ignored");
            Assert.That(grid.MaxHeightInBand(LatitudeOf(28), LatitudeOf(32)), Is.GreaterThanOrEqualTo(grid.Sample(LatitudeOf(30), 10.5 * step).Height));
            Assert.That(grid.HighestHeight, Is.GreaterThanOrEqualTo(10 + Scale * 6000));
        }

        [Test]
        public void The_terrain_normal_follows_the_analytic_gradient_of_the_surface()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var registry = new HeightFieldRegistry();
            // A quadratic bowl-and-ridge ~ 100 m of relief over 3.5 km, so the normal tilts by a few degrees.
            registry.Register(TestBodies.Moon, new BodyHeightField(Grid(24, 24, (r, c) => 4 * Quadratic(r, c)), null, 1));
            registry.CommitStaged(TestBodies.Moon); // staged until committed (a session commits it before the first step)
            var terrain = new HeightFieldTerrain(catalog, registry, new NoTerrain());
            double radius = catalog.Get(TestBodies.Moon).Radius;

            var random = new Pcg32(1, 2);
            for (int i = 0; i < 50; i++)
            {
                double u = 2 + 18 * random.NextDouble(), v = 2 + 18 * random.NextDouble();
                double lat = -v * Step, lon = u * Step;
                Vector3d normal = terrain.NormalAt(TestBodies.Moon, new GeodeticCoordinate(lat, lon, 0));

                // Independent: the cross product of central differences of the surface points P = (R + h)·û.
                Vector3d P(double phi, double lambda) => TerrainNormal.Radial(phi, lambda) * (radius + terrain.HeightAt(TestBodies.Moon, new GeodeticCoordinate(phi, lambda, 0)));
                const double d = 1e-7;
                Vector3d alongLon = P(lat, lon + d) - P(lat, lon - d), alongLat = P(lat + d, lon) - P(lat - d, lon);
                Vector3d reference = Vector3d.Cross(alongLon, alongLat).Normalized;
                Assert.That(Vector3d.Distance(normal, reference), Is.LessThan(1e-4));
                Assert.That(Vector3d.Angle(normal, TerrainNormal.Radial(lat, lon)), Is.GreaterThan(1e-3), "the ground is not level here");
            }
        }

        [Test]
        public void A_detail_grid_blends_in_C1_and_wins_inside()
        {
            HeightGrid coarse = Grid(40, 40, (r, c) => 100, -0.0, 0.0, 4 * Step);
            HeightGrid fine = Grid(60, 60, (r, c) => 300 + Quadratic(r, c) / 50, -10 * Step, 10 * Step);
            var field = new BodyHeightField(coarse, new[] { fine }, 8);

            Assert.That(field.Sample(-40 * Step, 40 * Step).Height, Is.EqualTo(fine.Sample(-40 * Step, 40 * Step).Height).Within(1e-9), "inside: the detail");
            Assert.That(field.Sample(-100 * Step, 100 * Step).Height, Is.EqualTo(10 + Scale * 100).Within(1e-9), "outside: the base");

            // Across the blend band along a row: finite differences match the analytic slope (no kink, no jump).
            double worst = 0;
            for (double u = 0.0; u < 12; u += 0.37)
            {
                double lon = 10 * Step + u * Step, lat = -40 * Step;
                double h = 1e-4 * Step;
                double fd = (field.Sample(lat, lon + h).Height - field.Sample(lat, lon - h).Height) / (2 * h);
                worst = System.Math.Max(worst, System.Math.Abs(fd - field.Sample(lat, lon).DLongitude) * Step);
            }

            Assert.That(worst, Is.LessThan(1e-4), "m per cell");
        }

        [Test]
        public void Radar_altitude_and_the_segment_query_find_a_synthetic_hill()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var frames = new BodyFrames(catalog);
            var registry = new HeightFieldRegistry();
            // A paraboloid hill, 500 m high, centred on row/column 20 (exactly reproduced).
            registry.Register(TestBodies.Moon, new BodyHeightField(Grid(41, 41, (r, c) => 1000 - ((r - 20) * (r - 20) + (c - 20) * (c - 20))), null, 1));
            registry.CommitStaged(TestBodies.Moon); // staged until committed (a session commits it before the first step)
            var terrain = new HeightFieldTerrain(catalog, registry, new NoTerrain());
            var query = new SurfaceQuery(frames, terrain);
            double radius = catalog.Get(TestBodies.Moon).Radius;
            double top = 10 + Scale * 1000;

            const double time = 1234.5;
            var summit = new GeodeticCoordinate(-20 * Step, 20 * Step, 750.0);
            Vector3d above = frames.SurfacePosition(TestBodies.Moon, summit, time);
            Assert.That(query.AltitudeAboveGround(TestBodies.Moon, above, time), Is.EqualTo(750 - top).Within(1e-6));

            // On the flank, 5 cells out: h = 10 + 0.5·(1000 − 25).
            var flank = new GeodeticCoordinate(-20 * Step, 25 * Step, 900.0);
            Vector3d overFlank = frames.SurfacePosition(TestBodies.Moon, flank, time);
            Assert.That(query.AltitudeAboveGround(TestBodies.Moon, overFlank, time), Is.EqualTo(900 - (10 + Scale * 975)).Within(1e-6));

            // A slanted segment from high over one side, down through the hill: the hit is on the ground.
            Vector3d from = frames.SurfacePosition(TestBodies.Moon, new GeodeticCoordinate(-20 * Step, 5 * Step, 2000), time);
            Vector3d to = frames.SurfacePosition(TestBodies.Moon, new GeodeticCoordinate(-20 * Step, 22 * Step, 0), time);
            Assert.That(query.TryIntersect(TestBodies.Moon, from, to, time, out double fraction), Is.True);
            Vector3d hit = Vector3d.Lerp(from, to, fraction);
            Assert.That(query.AltitudeAboveGround(TestBodies.Moon, hit, time), Is.EqualTo(0).Within(1e-6));
            Assert.That(query.TryIntersect(TestBodies.Moon, from, frames.SurfacePosition(TestBodies.Moon, new GeodeticCoordinate(-20 * Step, 5 * Step, 1000), time), time, out _), Is.False);
            Assert.That(radius, Is.EqualTo(1.7374e6));
        }
    }
}
