using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="ILandingSiteReadouts"/>.
    /// <list type="bullet">
    /// <item>Slope: the largest angle between the terrain normal (<see cref="ITerrainModel.NormalAt"/>) and the local vertical at
    /// the site and at four points <see cref="FootprintRadius"/> north, south, east and west of it.</item>
    /// <item>Sun elevation: asin(û·ŝ) with û the site's vertical and ŝ the unit vector from the body to the catalog's root
    /// (the Sun), −(position of the body relative to the root) from the ephemeris.</item>
    /// <item>Range and bearing: great circle on the reference sphere from the point below the vehicle (haversine; initial bearing
    /// atan2(sin Δλ cos φ₂, cos φ₁ sin φ₂ − sin φ₁ cos φ₂ cos Δλ)).</item>
    /// <item>Next pass: the vehicle's orbit plane n̂ = unit(r × v); the pass time solved by three fixed-point steps — the site's
    /// angle ahead along the orbit over the mean motion √(μ/a³), the site turning with the body meanwhile; crossrange
    /// R·asin(ŝ·n̂) then (positive toward the orbit normal: north of an eastward track).</item>
    /// </list>
    /// </summary>
    public sealed class LandingSiteReadouts : ILandingSiteReadouts
    {
        /// <summary>Fixed-point steps for the next pass (the site moves 0.55°/h on the Moon: three converge far below a metre).</summary>
        const int PassIterations = 3;

        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;

        /// <param name="footprintRadius">The lander's footprint radius over which the slope is sampled, m (UX §7.3: the pads' 5.5 m).</param>
        public LandingSiteReadouts(IBodyCatalog catalog, IEphemeris ephemeris, IBodyFrames frames, ITerrainModel terrain, IUniverseReader universe,
            IFlightPlanReader plans, double footprintRadius)
        {
            if (!(footprintRadius > 0)) throw new ArgumentOutOfRangeException(nameof(footprintRadius));
            _catalog = catalog;
            _ephemeris = ephemeris;
            _frames = frames;
            _terrain = terrain;
            _universe = universe;
            _plans = plans;
            FootprintRadius = footprintRadius;
        }

        /// <summary>m.</summary>
        public double FootprintRadius { get; }

        public bool TryGetTarget(VehicleId vehicle, out SiteReadout readout)
        {
            PlanTarget target = _plans.TargetOf(vehicle);
            readout = target.IsSite ? At(target.Body, target.Latitude, target.Longitude, vehicle, _universe.Time) : default;
            return target.IsSite;
        }

        public double SunElevation(BodyId body, double latitude, double longitude, double time)
        {
            BodyId root = _catalog.Root;
            if (body == root)
            {
                return double.NaN;
            }

            Vector3d sun = -_ephemeris.StateRelativeTo(body, root, time).Position;
            Vector3d up = _frames.SurfacePosition(body, new GeodeticCoordinate(latitude, longitude, 0), time).Normalized;
            return System.Math.Asin(MathD.Clamp(Vector3d.Dot(up, sun.Normalized), -1, 1));
        }

        public double SunAzimuth(BodyId body, double latitude, double longitude, double time)
        {
            BodyId root = _catalog.Root;
            if (body == root)
            {
                return double.NaN;
            }

            Vector3d sun = -_ephemeris.StateRelativeTo(body, root, time).Position;
            Vector3d local = _frames.LocalFrameToInertial(body, new GeodeticCoordinate(latitude, longitude, 0), time).Inverse.Rotate(sun);
            return MathD.WrapTwoPi(System.Math.Atan2(local.X, local.Y));
        }

        public SiteReadout At(BodyId body, double latitude, double longitude, VehicleId vehicle, double time)
        {
            double radius = _catalog.Get(body).Radius;
            var site = new GeodeticCoordinate(latitude, longitude, 0);
            double elevation = _terrain.HeightAt(body, site);
            double dLat = FootprintRadius / radius, dLon = FootprintRadius / (radius * System.Math.Max(1e-6, System.Math.Cos(latitude)));
            double slope = System.Math.Max(Tilt(body, latitude, longitude),
                System.Math.Max(System.Math.Max(Tilt(body, latitude + dLat, longitude), Tilt(body, latitude - dLat, longitude)),
                    System.Math.Max(Tilt(body, latitude, longitude + dLon), Tilt(body, latitude, longitude - dLon))));
            double sun = SunElevation(body, latitude, longitude, time);

            double range = double.NaN, bearing = double.NaN, crossrange = double.NaN, pass = double.NaN;
            if (_universe.TryGetVehicle(vehicle, out IVehicleReader reader) && reader.ReferenceBody == body)
            {
                GeodeticCoordinate below = _frames.ToGeodetic(body, reader.Position, time);
                double phi1 = below.Latitude, phi2 = latitude, dl = longitude - below.Longitude;
                double h = System.Math.Pow(System.Math.Sin(0.5 * (phi2 - phi1)), 2) + System.Math.Cos(phi1) * System.Math.Cos(phi2) * System.Math.Pow(System.Math.Sin(0.5 * dl), 2);
                range = 2 * radius * System.Math.Asin(System.Math.Sqrt(MathD.Clamp01(h)));
                bearing = System.Math.Atan2(System.Math.Sin(dl) * System.Math.Cos(phi2),
                    System.Math.Cos(phi1) * System.Math.Sin(phi2) - System.Math.Sin(phi1) * System.Math.Cos(phi2) * System.Math.Cos(dl));
                NextPass(body, site, reader, time, radius, out pass, out crossrange);
            }

            return new SiteReadout(latitude, longitude, elevation, slope, sun, range, bearing, crossrange, pass);
        }

        void NextPass(BodyId body, GeodeticCoordinate site, IVehicleReader vehicle, double time, double radius, out double pass, out double crossrange)
        {
            double mu = _catalog.Get(body).GravitationalParameter;
            Vector3d r = vehicle.Position, v = vehicle.Velocity;
            Vector3d normal = Vector3d.Cross(r, v).Normalized;
            double alpha = 2.0 / r.Magnitude - v.SqrMagnitude / mu;
            double motion = alpha > 0 ? System.Math.Sqrt(mu * alpha * alpha * alpha) : Vector3d.Cross(r, v).Magnitude / r.SqrMagnitude;
            Vector3d along = r.Normalized;
            pass = time;
            Vector3d target = Vector3d.Zero;
            for (int i = 0; i <= PassIterations; i++)
            {
                target = _frames.SurfacePosition(body, site, pass).Normalized;
                Vector3d projected = target - normal * Vector3d.Dot(target, normal);
                double angle = System.Math.Atan2(Vector3d.Dot(normal, Vector3d.Cross(along, projected)), Vector3d.Dot(along, projected));
                pass = time + (angle < 0 ? angle + MathD.TwoPi : angle) / motion;
            }

            crossrange = radius * System.Math.Asin(MathD.Clamp(Vector3d.Dot(target, normal), -1, 1));
        }

        double Tilt(BodyId body, double latitude, double longitude)
        {
            Vector3d normal = _terrain.NormalAt(body, new GeodeticCoordinate(latitude, longitude, 0));
            Vector3d up = TerrainNormal.Radial(latitude, longitude);
            return Vector3d.Angle(normal, up);
        }
    }
}
