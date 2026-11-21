using System.IO;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The real Moon from the shipped LOLA grids (LDEM_16 global, the SLDEM2015 equatorial band (64 px/deg), the Tranquillitatis LDEM_256 tile), as the engine side
    /// registers them, when the Git LFS files are checked out; tests fall back to a synthetic plane otherwise.
    /// </summary>
    public static class LolaTerrain
    {
        const string Folder = "Assets/_Project/Art/Planets/Moon/";

        /// <summary>The LOLA terrain over <paramref name="catalog"/> (the other bodies flat at 0 m); false when the grids are absent.</summary>
        public static bool TryLoad(BodyCatalog catalog, out ITerrainModel terrain)
        {
            terrain = null;
            if (!TryDecode(out BodyHeightField moon))
            {
                return false;
            }

            var registry = new HeightFieldRegistry();
            registry.Register(TestBodies.Moon, moon);
            registry.CommitStaged(TestBodies.Moon); // staged until committed (a session commits it before the first step)
            terrain = new HeightFieldTerrain(catalog, registry, new SphericalTerrain(catalog, null, null, 0.0));
            return true;
        }

        /// <summary>The Moon's height field (LDEM_16 with the SLDEM2015 band and the site tile blended in), as the engine side decodes it; false when the grids are absent.</summary>
        public static bool TryDecode(out BodyHeightField moon)
        {
            moon = null;
            byte[] global = Find("moon_lola_ldem16.bytes"), band = Find("moon_sldem2015_band64.bytes"), tile = Find("moon_lola_tranquillitatis_256.bytes");
            if (global == null || band == null || tile == null)
            {
                return false;
            }

            var decoder = new HeightGridDecoder();
            moon = new BodyHeightField(decoder.Decode(global, TestBodies.MoonRadius),
                new[] { decoder.Decode(band, TestBodies.MoonRadius), decoder.Decode(tile, TestBodies.MoonRadius) }, 32);
            return true;
        }

        static byte[] Find(string name)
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
            return File.Exists(local) && new FileInfo(local).Length > 1024 ? File.ReadAllBytes(local) : null;
        }
    }
}
