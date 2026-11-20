using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>Test double: synthetic relief — <c>highland</c> m above the datum poleward of <c>edge</c> (|lat|), the datum elsewhere, on every body.</summary>
    public sealed class BandTerrain : ITerrainModel
    {
        readonly double _edge;
        readonly double _highland;
        readonly double _lowland;

        public BandTerrain(double edge, double highland, double lowland = 0.0)
        {
            _edge = edge;
            _highland = highland;
            _lowland = lowland;
        }

        public double HeightAt(BodyId body, GeodeticCoordinate where) => System.Math.Abs(where.Latitude) > _edge ? _highland : _lowland;

        public Vector3d NormalAt(BodyId body, GeodeticCoordinate where) => TerrainNormal.Radial(where.Latitude, where.Longitude);

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where) => SurfaceKind.Land;

        public double MaxHeight(BodyId body) => System.Math.Max(_highland, _lowland);

        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude) =>
            maxLatitude > _edge || minLatitude < -_edge ? MaxHeight(body) : _lowland;
    }
}
