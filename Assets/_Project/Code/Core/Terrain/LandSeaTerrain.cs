using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// An <see cref="ITerrainModel"/> decorator that knows the sea (M5 brief §G): where the inner terrain says
    /// <see cref="SurfaceKind.Land"/> and the body's land/sea mask (<see cref="ILandSeaMaskSource"/>) marks the cell water, the kind is
    /// <see cref="SurfaceKind.Water"/>; heights, normals and bounds are the inner terrain's (the sea is the reference sphere: Earth
    /// stays a sphere, sea level = R_E — a real ellipsoid's sea sits ~10 km lower at 30° latitude; stated). A pad stays a pad.
    /// </summary>
    public sealed class LandSeaTerrain : ITerrainModel
    {
        readonly ITerrainModel _inner;
        readonly ILandSeaMaskSource _masks;

        public LandSeaTerrain(ITerrainModel inner, ILandSeaMaskSource masks)
        {
            _inner = inner;
            _masks = masks;
        }

        public double HeightAt(BodyId body, GeodeticCoordinate where) => _inner.HeightAt(body, where);

        public Vector3d NormalAt(BodyId body, GeodeticCoordinate where) => _inner.NormalAt(body, where);

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where)
        {
            SurfaceKind kind = _inner.KindAt(body, where);
            return kind == SurfaceKind.Land && _masks.TryGet(body, out LandSeaMask mask) && mask.IsWater(where.Latitude, where.Longitude)
                ? SurfaceKind.Water
                : kind;
        }

        public double MaxHeight(BodyId body) => _inner.MaxHeight(body);

        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude) => _inner.MaxHeightInBand(body, minLatitude, maxLatitude);
    }
}
