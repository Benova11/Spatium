using System.Collections.Generic;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The terrain's level of detail (pure; allocation-free): walks the cube-sphere quadtree from the six faces, skips patches
    /// wholly beyond the horizon, and splits a patch while it is larger than the quality tier's split distance allows at its
    /// distance from the camera. A patch is replaced by its children only once all of them are built, so the ground never has a
    /// hole while finer patches load: until then the parent is drawn and the children are requested.
    /// </summary>
    public interface ITerrainPatchSelection
    {
        /// <summary>
        /// Fills <paramref name="draw"/> with the patches to draw now and <paramref name="request"/> with the patches to build,
        /// coarse before fine (both cleared first).
        /// </summary>
        void Select(in TerrainView view, ITerrainPatchCache built, List<TerrainPatchKey> draw, List<TerrainPatchKey> request);
    }
}
