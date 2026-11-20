using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The ground from data (brief §E): a body with a DEM (<see cref="IHeightFieldSource"/>) is that height field — bicubic,
    /// C¹, its normal from the analytic gradient (<see cref="TerrainNormal.FromGradient"/>), surface kind
    /// <see cref="SurfaceKind.Land"/>; every other body is answered by the analytic ground it wraps (the spherical terrain
    /// with its launch pads: the Earth keeps its flat ground and pad).
    /// </summary>
    public sealed class HeightFieldTerrain : ITerrainModel
    {
        readonly IBodyCatalog _catalog;
        readonly IHeightFieldSource _fields;
        readonly ITerrainModel _analytic;

        public HeightFieldTerrain(IBodyCatalog catalog, IHeightFieldSource fields, ITerrainModel analytic)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _fields = fields ?? throw new ArgumentNullException(nameof(fields));
            _analytic = analytic ?? throw new ArgumentNullException(nameof(analytic));
        }

        public double HeightAt(BodyId body, GeodeticCoordinate where) =>
            _fields.TryGet(body, out BodyHeightField field) ? field.Sample(where.Latitude, where.Longitude).Height : _analytic.HeightAt(body, where);

        public Vector3d NormalAt(BodyId body, GeodeticCoordinate where)
        {
            if (!_fields.TryGet(body, out BodyHeightField field))
            {
                return _analytic.NormalAt(body, where);
            }

            HeightSample sample = field.Sample(where.Latitude, where.Longitude);
            return TerrainNormal.FromGradient(where.Latitude, where.Longitude, _catalog.Get(body).Radius + sample.Height, sample.DLatitude, sample.DLongitude);
        }

        public SurfaceKind KindAt(BodyId body, GeodeticCoordinate where) =>
            _fields.TryGet(body, out _) ? SurfaceKind.Land : _analytic.KindAt(body, where);

        public double MaxHeight(BodyId body) =>
            _fields.TryGet(body, out BodyHeightField field) ? field.HighestHeight : _analytic.MaxHeight(body);

        public double MaxHeightInBand(BodyId body, double minLatitude, double maxLatitude) =>
            _fields.TryGet(body, out BodyHeightField field) ? field.MaxHeightInBand(minLatitude, maxLatitude) : _analytic.MaxHeightInBand(body, minLatitude, maxLatitude);
    }
}
