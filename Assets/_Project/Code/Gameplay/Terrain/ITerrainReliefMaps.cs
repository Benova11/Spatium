using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>The coarse relief maps of the bodies' height fields, built off the main thread on first request (main-thread API).</summary>
    public interface ITerrainReliefMaps
    {
        /// <summary>The map of <paramref name="field"/> once built; false (and the build started) until then.</summary>
        bool TryGet(BodyHeightField field, out TerrainReliefMap map);
    }
}
