using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>Test double: no ground anywhere (free-space and loop tests that place vehicles inside a body's radius).</summary>
    public sealed class NoTerrain : ITerrainModel
    {
        public double HeightAt(BodyId body, GeodeticCoordinate where) => double.NegativeInfinity;

        public Vector3d NormalAt(BodyId body, GeodeticCoordinate where) => TerrainNormal.Radial(where.Latitude, where.Longitude);

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where) => SurfaceKind.Land;

        public double MaxHeight(BodyId body) => double.NegativeInfinity;

        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude) => double.NegativeInfinity;
    }
}
