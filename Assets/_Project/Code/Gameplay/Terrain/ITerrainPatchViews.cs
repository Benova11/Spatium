using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The factory and pool of terrain patch views (rules §7): a view with its own mesh is taken, filled from a built patch and
    /// given back; everything it created (game objects, meshes) is destroyed with the session's scope.
    /// </summary>
    public interface ITerrainPatchViews
    {
        /// <summary>A view (hidden) whose mesh holds <paramref name="patch"/>, drawn with <paramref name="body"/>'s surface material.</summary>
        TerrainPatchView Acquire(BodyId body, TerrainPatchData patch);

        /// <summary>Makes free views (with their meshes) until <paramref name="count"/> exist: session start, so flight does not.</summary>
        void Warm(int count);

        /// <summary>Hides the view and keeps it for reuse.</summary>
        void Release(TerrainPatchView view);
    }
}
