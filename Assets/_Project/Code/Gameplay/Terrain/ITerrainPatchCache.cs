namespace Spatium.Gameplay.Terrain
{
    /// <summary>Which patches are built and ready to draw (asked by the quadtree selection while it walks).</summary>
    public interface ITerrainPatchCache
    {
        bool IsBuilt(TerrainPatchKey key);

        /// <summary>A built patch's ground range above the reference radius (its grid vertices'), m; false when it is not built.</summary>
        bool TryGetHeights(TerrainPatchKey key, out double lowest, out double highest);
    }
}
