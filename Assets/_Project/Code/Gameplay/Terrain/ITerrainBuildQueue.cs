using Spatium.Core.Bodies;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Builds terrain patches off the main thread (rules §13): the main thread starts jobs and takes finished ones; the meshes
    /// are computed on background workers into pooled buffers (no allocation once warm). Main-thread only, except the workers.
    /// </summary>
    public interface ITerrainBuildQueue
    {
        /// <summary>Jobs started and not yet taken back.</summary>
        int InFlight { get; }

        /// <summary>
        /// Starts building <paramref name="key"/> of <paramref name="body"/>, its horizon baked toward <paramref name="sun"/>
        /// (body-fixed unit; zero for none); false when the queue is full.
        /// </summary>
        bool TryStart(BodyId body, TerrainPatchKey key, BodyHeightField field, double radius, Spatium.Core.Math.Vector3d sun);

        /// <summary>Takes one finished patch, if any; hand its buffer back with <see cref="Recycle"/> once uploaded.</summary>
        bool TryTakeFinished(out TerrainPatchData patch);

        /// <summary>Returns a taken buffer to the pool.</summary>
        void Recycle(TerrainPatchData patch);
    }
}
