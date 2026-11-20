using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The reference <see cref="IRailsFloor"/>, from the body catalog's atmospheres and the terrain's highest ground in the
    /// latitude band the orbit covers (<see cref="OrbitLatitudeBand"/>, <see cref="ITerrainModel.MaxHeightInBand"/>; brief §E).
    /// </summary>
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

        public double Radius(BodyId body, StateVector state)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            double atmosphere = definition.Atmosphere.HasAtmosphere ? definition.Atmosphere.Height : double.NegativeInfinity;
            double latitude = OrbitLatitudeBand.MaxLatitude(state, definition.RotationAxis);
            double ground = _terrain.MaxHeightInBand(body, -latitude, latitude);
            return definition.Radius + System.Math.Max(atmosphere, ground + _settings.SurfaceMargin);
        }

        public WarpLimitReason Below(VehicleState vehicle)
        {
            double floor = Radius(vehicle.ReferenceBody, vehicle.State);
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
