using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>What the quadtree selection looks from: the camera in the body's body-fixed frame and the body's ground.</summary>
    public readonly struct TerrainView
    {
        public TerrainView(Vector3d camera, Vector3d forward, double radius, double lowestGround, BodyHeightField field, TerrainReliefMap relief)
        {
            Relief = relief;
            Camera = camera;
            Forward = forward;
            Radius = radius;
            LowestGround = lowestGround;
            Field = field;
        }

        /// <summary>The camera, body-fixed, m from the body's centre.</summary>
        public Vector3d Camera { get; }

        /// <summary>The camera's view direction, body-fixed (unit).</summary>
        public Vector3d Forward { get; }

        /// <summary>The body's reference radius, m.</summary>
        public double Radius { get; }

        /// <summary>The lowest ground relative to the reference radius, m.</summary>
        public double LowestGround { get; }

        /// <summary>The body's height field (its band maxima bound each patch from above).</summary>
        public BodyHeightField Field { get; }

        /// <summary>The field's coarse relief map for tighter horizon bounds; null until it is built (the global bounds hold).</summary>
        public TerrainReliefMap Relief { get; }
    }
}
