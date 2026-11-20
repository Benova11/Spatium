using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test double: one body's ground is an exact plane (analytic), through the point at <c>site</c> on the reference sphere,
    /// tilted by <c>slope</c> so that it falls toward the east: normal n = cos θ·up + sin θ·east (body-fixed). The height
    /// along the radial line through a place is where it meets the plane: r = (P₀·n)/(û·n), h = r − R. Other bodies: none.
    /// </summary>
    public sealed class PlaneTerrain : ITerrainModel
    {
        readonly BodyId _body;
        readonly double _radius;
        readonly Vector3d _point, _normal;

        public PlaneTerrain(BodyId body, double radius, GeodeticCoordinate site, double slope)
        {
            _body = body;
            _radius = radius;
            Vector3d up = TerrainNormal.Radial(site.Latitude, site.Longitude);
            var east = new Vector3d(-System.Math.Sin(site.Longitude), System.Math.Cos(site.Longitude), 0);
            _point = up * radius;
            _normal = up * System.Math.Cos(slope) + east * System.Math.Sin(slope);
        }

        /// <summary>The plane's normal, body-fixed.</summary>
        public Vector3d Normal => _normal;

        public double HeightAt(BodyId body, GeodeticCoordinate where)
        {
            if (body != _body)
            {
                return double.NegativeInfinity;
            }

            Vector3d u = TerrainNormal.Radial(where.Latitude, where.Longitude);
            return Vector3d.Dot(_point, _normal) / Vector3d.Dot(u, _normal) - _radius;
        }

        public Vector3d NormalAt(BodyId body, GeodeticCoordinate where) => _normal;

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where) => SurfaceKind.Land;

        public double MaxHeight(BodyId body) => double.PositiveInfinity;

        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude) => double.PositiveInfinity;
    }
}
