using Spatium.Core.Bodies;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainActivation"/>
    public sealed class TerrainActivation : ITerrainActivation
    {
        readonly IHeightFieldSource _fields;
        readonly IBodyCatalog _bodies;
        readonly ITerrainRelief _relief;
        readonly TerrainSettings _settings;

        public TerrainActivation(IHeightFieldSource fields, IBodyCatalog bodies, ITerrainRelief relief, TerrainSettings settings)
        {
            _fields = fields;
            _bodies = bodies;
            _relief = relief;
            _settings = settings;
        }

        public bool IsActive(BodyId body, double altitude, out BodyHeightField field) =>
            _fields.TryGet(body, out field) && altitude < _settings.ActivationAltitude;

        public double SkyGroundRadius(BodyId body, double altitude)
        {
            double radius = _bodies.Get(body).Radius;
            return IsActive(body, altitude, out _) ? radius + _relief.LowestGround(body) - _settings.SkyGroundMargin : radius;
        }
    }
}
