using System.IO;
using NUnit.Framework;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>The shipped Earth land/sea mask (NASA GPM IMERG 0.1°, Git LFS), read from the repository for the missions that splash down.</summary>
    public static class EarthMask
    {
        const string File = "Assets/_Project/Art/Planets/Earth/earth_landsea_01deg.bytes";

        /// <summary>The decoded mask; false when the Git LFS file is not checked out (a pointer file).</summary>
        public static bool TryLoad(out LandSeaMask mask)
        {
            mask = null;
            string directory = TestContext.CurrentContext.TestDirectory;
            for (int i = 0; i < 8 && directory != null; i++, directory = Path.GetDirectoryName(directory))
            {
                string path = Path.Combine(directory, File);
                if (System.IO.File.Exists(path) && new FileInfo(path).Length > 1024)
                {
                    mask = new LandSeaMaskDecoder().Decode(System.IO.File.ReadAllBytes(path));
                    return true;
                }
            }

            return false;
        }
    }
}
