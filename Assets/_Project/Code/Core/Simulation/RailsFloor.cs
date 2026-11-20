using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>The reference <see cref="IRailsFloor"/>, from the body catalog's atmospheres and the terrain's highest ground.</summary>
    public sealed class RailsFloor : IRailsFloor
    {
        readonly IBodyCatalog _catalog;
        readonly ITerrainModel _terrain;
        readonly RailsSettings _settings;

        public RailsFloor(IBodyCatalog catalog, ITerrainModel terrain, RailsSettings settings)
        {
            _catalog = catalog;
            _terrain = terrain;
            _settings = settings;
        }

        public double Radius(BodyId body)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            double atmosphere = definition.Atmosphere.HasAtmosphere ? definition.Atmosphere.Height : double.NegativeInfinity;
            return definition.Radius + System.Math.Max(atmosphere, _terrain.MaxHeight(body) + _settings.SurfaceMargin);
        }

        public WarpLimitReason Below(VehicleState vehicle)
        {
            double floor = Radius(vehicle.ReferenceBody);
            double r = vehicle.Position.Magnitude;
            bool descending = Vector3d.Dot(vehicle.Position, vehicle.Velocity) < 0;
            bool below = r <= floor || (descending && r < floor + _settings.BoundaryTolerance);
            if (!below)
            {
                return WarpLimitReason.None;
            }

            CelestialBodyDefinition body = _catalog.Get(vehicle.ReferenceBody);
            double top = body.Radius + body.Atmosphere.Height;
            bool inAtmosphere = body.Atmosphere.HasAtmosphere && (r <= top || (descending && r < top + _settings.BoundaryTolerance));
            return inAtmosphere ? WarpLimitReason.InAtmosphere : WarpLimitReason.NearSurface;
        }
    }
}
