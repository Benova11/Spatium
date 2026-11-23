using System.IO;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Terrain
{
    /// <summary>
    /// The Earth's land/sea mask (M5 brief §G): the SLM1 bytes decode to the bits they hold; the terrain reads water where the mask says
    /// and keeps the pad a pad; and the shipped NASA mask agrees with known places (exact), when its Git LFS file is checked out.
    /// </summary>
    public sealed class LandSeaMaskTests
    {
        const double Deg = MathD.DegreesToRadians;

        /// <summary>A synthetic 16 × 4 mask (west half water in the northern rows) through SLM1 bytes: the decoder and the terrain read it back.</summary>
        [Test]
        public void A_synthetic_mask_decodes_and_the_terrain_reads_water_from_it()
        {
            // Rows 0–1 (north): columns 0–7 water; rows 2–3 all land. 16 columns of 22.5°, 4 rows of 45°.
            var bits = new byte[] { 0xFF, 0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0x00 };
            byte[] data = Encode(16, 4, 67.5, -168.75, -45, 22.5, bits);
            LandSeaMask mask = new LandSeaMaskDecoder().Decode(data);
            Assert.That(mask.Columns, Is.EqualTo(16));
            Assert.That(mask.IsWater(60 * Deg, -150 * Deg), Is.True);
            Assert.That(mask.IsWater(60 * Deg, 30 * Deg), Is.False, "east half");
            Assert.That(mask.IsWater(-60 * Deg, -150 * Deg), Is.False, "south rows");
            Assert.That(mask.IsWater(60 * Deg, 190 * Deg), Is.True, "longitude wraps (190° E = 170° W)");
            Assert.That(mask.WaterFraction(), Is.EqualTo(0.25).Within(1e-12));

            var masks = new LandSeaMaskRegistry();
            masks.Register(TestBodies.Earth, mask);
            ITerrainModel terrain = new LandSeaTerrain(TestSimulation.FlatGround(), masks);
            Assert.That(terrain.KindAt(TestBodies.Earth, new GeodeticCoordinate(60 * Deg, -150 * Deg, 0)), Is.EqualTo(SurfaceKind.Water));
            Assert.That(terrain.KindAt(TestBodies.Earth, new GeodeticCoordinate(-60 * Deg, -150 * Deg, 0)), Is.EqualTo(SurfaceKind.Land));
            Assert.That(terrain.KindAt(TestBodies.Moon, new GeodeticCoordinate(60 * Deg, -150 * Deg, 0)), Is.EqualTo(SurfaceKind.Land), "no mask: all land");
            Assert.That(terrain.KindAt(TestBodies.Earth, TestVehicles.Cape.Location), Is.EqualTo(SurfaceKind.Pad), "the pad stays the pad");
        }

        /// <summary>
        /// The shipped mask (NASA GPM IMERG, 0.1°) at known places: ocean — mid-Pacific (0, 160° W), the North Atlantic (40 N, 40 W), the
        /// Indian Ocean (20 S, 80 E), the Mediterranean (35 N, 18 E), the Gulf of Mexico (25 N, 90 W), the Apollo 11 and 17 splashdowns
        /// (13.3 N, 169.15 W; 17.88 S, 166.11 W), the Caspian (42 N, 50.5 E), the Black Sea, Lake Superior; land — the Sahara (23 N, 12 E),
        /// central Australia, Antarctica (80 S, 0), Greenland (72 N, 40 W), Paris, Moscow, the Amazon basin, inland Florida (28.5 N,
        /// 81 W), Hawaii's Big Island. The launch site's apron (28.5 N, 80.56 W) is on the coast: its 0.1° cell is mostly sea, so the mask
        /// says water — and the terrain says pad (the pad radius rules there).
        /// </summary>
        [Test]
        public void The_shipped_mask_knows_the_oceans_from_the_land()
        {
            byte[] data = Find("earth_landsea_01deg.bytes");
            if (data == null)
            {
                Assert.Ignore("The Git LFS mask is not checked out (tools/art/fetch-landsea.sh).");
            }

            LandSeaMask mask = new LandSeaMaskDecoder().Decode(data);
            (double lat, double lon, bool water)[] places =
            {
                (0, -160, true), (40, -40, true), (-20, 80, true), (35, 18, true), (25, -90, true), (13.3, -169.15, true), (-17.88, -166.11, true),
                (42, 50.5, true), (43.2, 34, true), (47.7, -87.5, true), (30, -140, true), (-30, -15, true),
                (23, 12, false), (-25, 134, false), (-80, 0, false), (72, -40, false), (48.85, 2.35, false), (55.75, 37.6, false), (-5, -60, false),
                (28.5, -81.0, false), (19.6, -155.5, false),
            };
            foreach ((double lat, double lon, bool water) in places)
            {
                Assert.That(mask.IsWater(lat * Deg, lon * Deg), Is.EqualTo(water), $"{lat}, {lon}");
            }

            TestContext.WriteLine($"water fraction of cells {mask.WaterFraction():F4}");
            var masks = new LandSeaMaskRegistry();
            masks.Register(TestBodies.Earth, mask);
            var terrain = new LandSeaTerrain(TestSimulation.FlatGround(), masks);
            Assert.That(mask.IsWater(TestVehicles.Cape.Location.Latitude, TestVehicles.Cape.Location.Longitude), Is.True, "the coastal cell");
            Assert.That(terrain.KindAt(TestBodies.Earth, TestVehicles.Cape.Location), Is.EqualTo(SurfaceKind.Pad), "the apron");
        }

        static byte[] Encode(int columns, int rows, double firstLat, double firstLon, double latStep, double lonStep, byte[] bits)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { (byte)'S', (byte)'L', (byte)'M', (byte)'1' });
                writer.Write(columns);
                writer.Write(rows);
                writer.Write(firstLat);
                writer.Write(firstLon);
                writer.Write(latStep);
                writer.Write(lonStep);
                writer.Write(bits);
                return stream.ToArray();
            }
        }

        static byte[] Find(string name)
        {
            const string folder = "Assets/_Project/Art/Planets/Earth/";
            string directory = TestContext.CurrentContext.TestDirectory;
            for (int i = 0; i < 8 && directory != null; i++, directory = Path.GetDirectoryName(directory))
            {
                string path = Path.Combine(directory, folder + name);
                if (File.Exists(path) && new FileInfo(path).Length > 1024)
                {
                    return File.ReadAllBytes(path);
                }
            }

            return null;
        }
    }
}
