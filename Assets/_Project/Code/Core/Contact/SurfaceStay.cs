using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="ISurfaceStay"/>. The site is the vehicle's centre of mass projected to the ground (geodetic latitude and
    /// longitude; the elevation is the terrain's height there); the sky from the ephemeris through the site's local frame (east, north,
    /// up): elevation asin(d·up), azimuth atan2(d·east, d·north). The Sun's rate is the elevation an hour on less now (the body's turn
    /// carries the site; the vehicle is held); the parent's phase is (1 + cos ψ)/2 with ψ the angle at the parent between the Sun and the
    /// site, waxing when it grows over the next hour. The stay counts from the last touchdown's first contact.
    /// </summary>
    public sealed class SurfaceStay : ISurfaceStay
    {
        const double Hour = 3600.0;

        readonly UniverseState _universe;
        readonly IBodyFrames _frames;
        readonly IEphemeris _ephemeris;
        readonly IBodyCatalog _bodies;
        readonly ITerrainModel _terrain;

        public SurfaceStay(UniverseState universe, IBodyFrames frames, IEphemeris ephemeris, IBodyCatalog bodies, ITerrainModel terrain)
        {
            _universe = universe;
            _frames = frames;
            _ephemeris = ephemeris;
            _bodies = bodies;
            _terrain = terrain;
        }

        public bool TryGet(VehicleId id, out SurfaceStayReadout stay)
        {
            stay = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.Situation != Situation.Landed)
            {
                return false;
            }

            double time = _universe.Time;
            BodyId body = vehicle.ReferenceBody;
            GeodeticCoordinate site = _frames.ToGeodetic(body, vehicle.Position, time);
            var ground = new GeodeticCoordinate(site.Latitude, site.Longitude, 0.0);
            double elevation = _terrain.HeightAt(body, ground);
            BodyId sun = _bodies.Root;

            Sky(body, ground, sun, time, out double sunElevation, out double sunAzimuth);
            Sky(body, ground, sun, time + Hour, out double sunLater, out _);

            BodyId parent = _bodies.Get(body).Parent;
            double parentElevation = double.NaN, parentAzimuth = double.NaN, phase = double.NaN;
            bool waxing = false;
            if (!parent.IsNone && parent != sun)
            {
                Sky(body, ground, parent, time, out parentElevation, out parentAzimuth);
                phase = Phase(body, ground, parent, sun, time);
                waxing = Phase(body, ground, parent, sun, time + Hour) > phase;
            }
            else
            {
                parent = BodyId.None;
            }

            TouchdownReport report = vehicle.Touchdown.LastReport;
            double landedFor = report != null ? time - report.Time : double.NaN;
            stay = new SurfaceStayReadout(landedFor, site.Latitude, site.Longitude, elevation, sunElevation, sunAzimuth, (sunLater - sunElevation) / Hour,
                parent, parentElevation, parentAzimuth, phase, waxing);
            return true;
        }

        /// <summary><paramref name="target"/>'s elevation and azimuth seen from <paramref name="site"/> on <paramref name="body"/> at <paramref name="time"/>.</summary>
        void Sky(BodyId body, GeodeticCoordinate site, BodyId target, double time, out double elevation, out double azimuth)
        {
            Vector3d where = _frames.SurfacePosition(body, site, time);
            Vector3d toward = (_ephemeris.StateRelativeTo(target, body, time).Position - where).Normalized;
            Vector3d local = _frames.LocalFrameToInertial(body, site, time).Inverse.Rotate(toward);
            elevation = System.Math.Asin(MathD.Clamp(local.Z, -1.0, 1.0));
            double azimuth0 = System.Math.Atan2(local.X, local.Y);
            azimuth = azimuth0 < 0 ? azimuth0 + 2.0 * System.Math.PI : azimuth0;
        }

        /// <summary>The illuminated fraction of <paramref name="parent"/> seen from the site: (1 + cos ψ)/2, ψ at the parent between the Sun and the site.</summary>
        double Phase(BodyId body, GeodeticCoordinate site, BodyId parent, BodyId sun, double time)
        {
            Vector3d where = _frames.SurfacePosition(body, site, time);
            Vector3d parentAt = _ephemeris.StateRelativeTo(parent, body, time).Position;
            Vector3d sunAt = _ephemeris.StateRelativeTo(sun, body, time).Position;
            double psi = Vector3d.Angle(sunAt - parentAt, where - parentAt);
            return 0.5 * (1.0 + System.Math.Cos(psi));
        }
    }
}
