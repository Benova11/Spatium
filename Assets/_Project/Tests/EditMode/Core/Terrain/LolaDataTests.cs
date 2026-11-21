using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Terrain
{
    /// <summary>
    /// The shipped LOLA grids (tools/art/fetch-lola.sh) decode onto the right places: published values, not the code's own.
    /// Skipped when the LFS files are not checked out.
    /// </summary>
    public sealed class LolaDataTests
    {
        const string Folder = "Assets/_Project/Art/Planets/Moon/";
        const double Degrees = System.Math.PI / 180.0;

        static byte[] Load(string name)
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            for (int i = 0; i < 8 && directory != null; i++, directory = Path.GetDirectoryName(directory))
            {
                string path = Path.Combine(directory, Folder + name);
                if (File.Exists(path) && new FileInfo(path).Length > 1024)
                {
                    return File.ReadAllBytes(path);
                }
            }

            string local = Path.Combine(Directory.GetCurrentDirectory(), Folder + name);
            if (File.Exists(local) && new FileInfo(local).Length > 1024)
            {
                return File.ReadAllBytes(local);
            }

            Assert.Ignore($"{name} is not checked out (Git LFS).");
            return null;
        }

        [Test]
        public void The_global_and_regional_grids_put_Apollo_11_on_the_mare_and_the_relief_in_its_published_range()
        {
            var decoder = new HeightGridDecoder();
            var watch = Stopwatch.StartNew();
            HeightGrid global = decoder.Decode(Load("moon_lola_ldem16.bytes"), TestBodies.MoonRadius);
            long globalMs = watch.ElapsedMilliseconds;
            HeightGrid band = decoder.Decode(Load("moon_sldem2015_band64.bytes"), TestBodies.MoonRadius);
            long bandMs = watch.ElapsedMilliseconds - globalMs;
            HeightGrid tile = decoder.Decode(Load("moon_lola_tranquillitatis_256.bytes"), TestBodies.MoonRadius);
            TestContext.WriteLine($"decode + band table: LDEM_16 {globalMs} ms, SLDEM2015 band {bandMs} ms, tile {watch.ElapsedMilliseconds - globalMs - bandMs} ms");

            Assert.That(global.Layout.WrapsLongitude && global.Layout.SpansPoles, Is.True);
            Assert.That(band.Layout.WrapsLongitude && !band.Layout.SpansPoles, Is.True, "the band goes all the way round");
            var field = new BodyHeightField(global, new[] { band, tile }, 32);

            // Apollo 11, 0.674° N 23.473° E (LROC): mare datum ≈ −1.9 km (brief §E, ±0.5).
            double apollo = field.Sample(0.674 * Degrees, 23.473 * Degrees).Height;
            double coarse = global.Sample(0.674 * Degrees, 23.473 * Degrees).Height;
            TestContext.WriteLine($"Apollo 11 site: {apollo:F1} m (tile), {coarse:F1} m (LDEM_16)");
            Assert.That(apollo, Is.EqualTo(-1900).Within(500));
            Assert.That(coarse, Is.EqualTo(apollo).Within(100), "the two products agree");
            // The band agrees with the global grid where both are smooth (the mare east of the site, 2° N 40° E).
            Assert.That(band.Sample(2 * Degrees, 40 * Degrees).Height, Is.EqualTo(global.Sample(2 * Degrees, 40 * Degrees).Height).Within(150),
                "the band and the global grid agree on the mare");

            // Global relief −9.13 … +10.79 km (Smith et al., GRL 37, 2010); the 1.9 km grid smooths the extremes a little.
            Assert.That(global.HighestHeight, Is.InRange(10000.0, 10790.0 * (1 + CatmullRom.OvershootFactor)));
            double equatorial = field.MaxHeightInBand(-2 * Degrees, 2 * Degrees);
            TestContext.WriteLine($"highest: global {global.HighestHeight:F0} m, |lat| ≤ 2° {equatorial:F0} m");
            Assert.That(equatorial, Is.LessThan(global.HighestHeight), "the equatorial band is lower than the far-side highlands");

            // Determinism: the same query, the same bits.
            Assert.That(field.Sample(0.7 * Degrees, 23.5 * Degrees).Height, Is.EqualTo(field.Sample(0.7 * Degrees, 23.5 * Degrees).Height));
        }

        /// <summary>A lunar orbit of periselene 15 km and aposelene 100 km above the datum, inclined <paramref name="inclination"/> to the lunar equator.</summary>
        static VehicleState DescentOrbit(BodyCatalog catalog, double periapsisAltitude, double inclination)
        {
            CelestialBodyDefinition moon = catalog.Get(TestBodies.Moon);
            Vector3d axis = moon.RotationAxis.Normalized;
            Vector3d node = Vector3d.Cross(axis, Vector3d.UnitX).Normalized;
            Vector3d along = Vector3d.Cross(axis, node);
            double rp = moon.Radius + periapsisAltitude, ra = moon.Radius + 100e3;
            double vp = System.Math.Sqrt(moon.GravitationalParameter * (2 / rp - 2 / (rp + ra)));
            return new VehicleState
            {
                ReferenceBody = TestBodies.Moon,
                Position = node * rp,
                Velocity = (along * System.Math.Cos(inclination) + axis * System.Math.Sin(inclination)) * vp,
                Situation = Situation.Coasting,
            };
        }

        [Test]
        public void Over_the_real_Moon_a_100_by_15_km_equatorial_orbit_goes_on_rails_and_a_100_by_5_km_one_does_not()
        {
            var decoder = new HeightGridDecoder();
            var registry = new HeightFieldRegistry();
            registry.Register(TestBodies.Moon, new BodyHeightField(decoder.Decode(Load("moon_lola_ldem16.bytes"), TestBodies.MoonRadius),
                new[] { decoder.Decode(Load("moon_sldem2015_band64.bytes"), TestBodies.MoonRadius),
                    decoder.Decode(Load("moon_lola_tranquillitatis_256.bytes"), TestBodies.MoonRadius) }, 32));
            registry.CommitStaged(TestBodies.Moon); // staged until committed (a session commits it before the first step)
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var terrain = new HeightFieldTerrain(catalog, registry, new NoTerrain());
            var floor = new RailsFloor(catalog, terrain, RailsSettings.Default);

            foreach (double inclination in new[] { 0.0, 1.0, 2.0, 5.0 })
            {
                VehicleState orbit = DescentOrbit(catalog, 15e3, inclination * Degrees);
                double floorAltitude = floor.Radius(TestBodies.Moon, orbit.State) - TestBodies.MoonRadius;
                TestContext.WriteLine($"i {inclination}°: band ground {terrain.MaxHeightInBand(TestBodies.Moon, -inclination * Degrees, inclination * Degrees):F0} m, " +
                    $"floor {floorAltitude:F0} m (margin {RailsSettings.Default.SurfaceMargin:F0} m), 100 × 15 km {floor.Below(orbit)}");
            }

            Assert.That(floor.Below(DescentOrbit(catalog, 15e3, 0)), Is.EqualTo(WarpLimitReason.None), "100 × 15 km equatorial: on rails");
            Assert.That(floor.Below(DescentOrbit(catalog, 15e3, 5.0 * Degrees)), Is.EqualTo(WarpLimitReason.None),
                "100 × 15 km at 5° to the equator: on rails (the margin is the brief's 2 km)");
            Assert.That(floor.Below(DescentOrbit(catalog, 5e3, 0)), Is.EqualTo(WarpLimitReason.NearSurface), "100 × 5 km: not");
        }
    }
}
