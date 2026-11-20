using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Spatium.Core.Bodies;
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
            HeightGrid tile = decoder.Decode(Load("moon_lola_tranquillitatis_256.bytes"), TestBodies.MoonRadius);
            TestContext.WriteLine($"decode + band table: LDEM_16 {globalMs} ms, tile {watch.ElapsedMilliseconds - globalMs} ms");

            Assert.That(global.Layout.WrapsLongitude && global.Layout.SpansPoles, Is.True);
            var field = new BodyHeightField(global, new[] { tile }, 32);

            // Apollo 11, 0.674° N 23.473° E (LROC): mare datum ≈ −1.9 km (brief §E, ±0.5).
            double apollo = field.Sample(0.674 * Degrees, 23.473 * Degrees).Height;
            double coarse = global.Sample(0.674 * Degrees, 23.473 * Degrees).Height;
            TestContext.WriteLine($"Apollo 11 site: {apollo:F1} m (tile), {coarse:F1} m (LDEM_16)");
            Assert.That(apollo, Is.EqualTo(-1900).Within(500));
            Assert.That(coarse, Is.EqualTo(apollo).Within(100), "the two products agree");

            // Global relief −9.13 … +10.79 km (Smith et al., GRL 37, 2010); the 1.9 km grid smooths the extremes a little.
            Assert.That(global.HighestHeight, Is.InRange(10000.0, 10790.0 * (1 + CatmullRom.OvershootFactor)));
            double equatorial = field.MaxHeightInBand(-2 * Degrees, 2 * Degrees);
            TestContext.WriteLine($"highest: global {global.HighestHeight:F0} m, |lat| ≤ 2° {equatorial:F0} m");
            Assert.That(equatorial, Is.LessThan(global.HighestHeight), "the equatorial band is lower than the far-side highlands");

            // Determinism: the same query, the same bits.
            Assert.That(field.Sample(0.7 * Degrees, 23.5 * Degrees).Height, Is.EqualTo(field.Sample(0.7 * Degrees, 23.5 * Degrees).Height));
        }
    }
}
