using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>One body's constant ground height for <see cref="SphericalTerrain"/>.</summary>
    public readonly struct BodySurfaceHeight
    {
        public BodySurfaceHeight(BodyId body, double height)
        {
            Body = body;
            Height = height;
        }

        public BodyId Body { get; }

        /// <summary>Ground height above the reference radius, m.</summary>
        public double Height { get; }
    }
}
