using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>Where the terrain finds each body's DEM (<see cref="BodyHeightField"/>); a body without one keeps its analytic ground.</summary>
    public interface IHeightFieldSource
    {
        /// <summary>The height field of <paramref name="body"/>, if it has one.</summary>
        bool TryGet(BodyId body, out BodyHeightField field);
    }
}
