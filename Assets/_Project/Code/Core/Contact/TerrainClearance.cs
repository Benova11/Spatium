using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>The least height over the ground along the path ahead (UX return-and-entry §6.1 <c>ascent.min_clearance_m</c>, <c>.clearance_at_range_m</c>).</summary>
    public readonly struct ClearanceAhead
    {
        public ClearanceAhead(double least, double time, double range)
        {
            Least = least;
            Time = time;
            Range = range;
        }

        /// <summary>The least height above the terrain along the path, m (negative: the path meets the ground).</summary>
        public double Least { get; }

        /// <summary>When the least height comes, s from now.</summary>
        public double Time { get; }

        /// <summary>Where it comes: the distance along the surface from the point below the vehicle now, m.</summary>
        public double Range { get; }
    }

    /// <summary>Terrain clearance ahead of a vehicle in flight over a surface (the airless ascent's <c>CLR</c> row, S5 T8).</summary>
    public interface ITerrainClearance
    {
        /// <summary>
        /// The least clearance over the next <paramref name="horizon"/> seconds, sampled every <paramref name="step"/>; false when the vehicle
        /// is unknown or not about a body with a surface.
        /// </summary>
        bool TryGetAhead(VehicleId vehicle, double horizon, double step, out ClearanceAhead clearance);
    }

    /// <summary>
    /// The reference <see cref="ITerrainClearance"/>: the path ahead is the two-body conic from the state now (exact on rails) with the proper
    /// acceleration sensed now held, ½·a·t² on top (thrust and drag kept as they are — under an ascent's thrust the path climbs, so the
    /// figure is the clearance if nothing changes); the height at each sample is the geodetic altitude at that time (the body turns under
    /// the path) less the terrain's height there. Deterministic, allocation-free.
    /// </summary>
    public sealed class TerrainClearance : ITerrainClearance
    {
        readonly Spatium.Core.Simulation.IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IOrbitMath _orbits;

        public TerrainClearance(Spatium.Core.Simulation.IUniverseReader universe, IBodyCatalog bodies, IBodyFrames frames, ITerrainModel terrain, IOrbitMath orbits)
        {
            _universe = universe;
            _bodies = bodies;
            _frames = frames;
            _terrain = terrain;
            _orbits = orbits;
        }

        public bool TryGetAhead(VehicleId vehicle, double horizon, double step, out ClearanceAhead clearance)
        {
            clearance = default;
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || !(horizon > 0) || !(step > 0))
            {
                return false;
            }

            BodyId body = reader.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            double mu = definition.GravitationalParameter, now = _universe.Time;
            var state = new StateVector(reader.Position, reader.Velocity);
            Vector3d proper = reader.ProperAcceleration;
            double least = double.PositiveInfinity, at = 0, range = 0;
            for (double t = 0; t <= horizon + 1e-9; t += step)
            {
                Vector3d position = (t > 0 ? _orbits.Propagate(state, mu, t).Position : state.Position) + proper * (0.5 * t * t);
                GeodeticCoordinate where = _frames.ToGeodetic(body, position, now + t);
                double height = where.Altitude - _terrain.HeightAt(body, where);
                if (height < least)
                {
                    least = height;
                    at = t;
                    range = definition.Radius * Vector3d.Angle(state.Position, position);
                }
            }

            clearance = new ClearanceAhead(least, at, range);
            return true;
        }
    }
}
