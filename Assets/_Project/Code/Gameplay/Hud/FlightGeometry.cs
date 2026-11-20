using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Interim <see cref="IFlightGeometry"/> over the existing Core services (swap for an adapter over <c>IOrbitReader</c>
    /// after the rails merge). Allocation-free.
    /// </summary>
    public sealed class FlightGeometry : IFlightGeometry
    {
        readonly IOrbitMath _orbits;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;

        public FlightGeometry(IOrbitMath orbits, IBodyFrames frames, IBodyCatalog bodies)
        {
            _orbits = orbits;
            _frames = frames;
            _bodies = bodies;
        }

        public FlightGeometryReading Read(IVehicleReader vehicle, double time)
        {
            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            StateVector state = vehicle.State;
            Vector3d r = state.Position;
            Vector3d v = state.Velocity;
            Vector3d surfaceVelocity = v - _frames.RotationVelocityAt(body.Id, r);

            var reading = new FlightGeometryReading
            {
                BodyRadius = body.Radius,
                AtmosphereHeight = body.Atmosphere.Height,
                Altitude = r.Magnitude - body.Radius,
                SpeedOrbital = v.Magnitude,
                SpeedSurface = surfaceVelocity.Magnitude,
                VerticalSpeed = Vector3d.Dot(v, r.Normalized),
            };

            ReadOrbit(vehicle, body, state, time, ref reading);
            ReadAttitude(vehicle, body, r, v, surfaceVelocity, ref reading);
            return reading;
        }

        void ReadOrbit(IVehicleReader vehicle, CelestialBodyDefinition body, StateVector state, double time, ref FlightGeometryReading reading)
        {
            reading.ApoapsisAltitude = reading.PeriapsisAltitude = double.NaN;
            reading.TimeToApoapsis = reading.TimeToPeriapsis = double.NaN;
            reading.Inclination = reading.Period = reading.TimeToImpact = double.NaN;
            if (!InFlight(vehicle.Situation))
            {
                return;
            }

            double mu = body.GravitationalParameter;
            OrbitalElements elements = _orbits.ElementsFromState(state, mu, time);
            reading.ClosedOrbit = elements.IsElliptic;
            reading.PeriapsisAltitude = _orbits.PeriapsisRadius(elements) - body.Radius;
            reading.TimeToPeriapsis = Finite(_orbits.TimeToPeriapsis(state, mu));

            Vector3d h = Vector3d.Cross(state.Position, state.Velocity);
            if (h.SqrMagnitude > 0)
            {
                // Inclination to the reference body's equator, not the ecliptic (UX spec §2.3).
                reading.Inclination = Vector3d.Angle(h, body.RotationAxis);
            }

            if (reading.ClosedOrbit)
            {
                reading.ApoapsisAltitude = _orbits.ApoapsisRadius(elements) - body.Radius;
                reading.TimeToApoapsis = Finite(_orbits.TimeToApoapsis(state, mu));
                reading.Period = _orbits.Period(elements, mu);
            }

            if (reading.PeriapsisAltitude < 0 && _orbits.TryGetTimeToRadius(state, mu, body.Radius, RadialDirection.Inward, out double impact))
            {
                reading.TimeToImpact = impact;
            }
        }

        void ReadAttitude(IVehicleReader vehicle, CelestialBodyDefinition body, Vector3d r, Vector3d v, Vector3d surfaceVelocity,
            ref FlightGeometryReading reading)
        {
            LocalAttitude.Frame(r, body.RotationAxis, out Vector3d east, out Vector3d north, out Vector3d up);
            QuaternionD attitude = vehicle.Attitude;
            reading.Angles = LocalAttitude.Angles(attitude, east, north, up);

            QuaternionD toVehicle = attitude.Inverse;
            reading.East = toVehicle.Rotate(east);
            reading.North = toVehicle.Rotate(north);
            reading.Up = toVehicle.Rotate(up);

            ManoeuvreBasis orbital = ManoeuvreBasis.At(new StateVector(r, v));
            reading.OrbitalPrograde = toVehicle.Rotate(orbital.Prograde);
            reading.OrbitalNormal = toVehicle.Rotate(orbital.Normal);
            reading.OrbitalRadial = toVehicle.Rotate(orbital.Radial);

            ManoeuvreBasis surface = ManoeuvreBasis.At(new StateVector(r, surfaceVelocity));
            reading.SurfacePrograde = toVehicle.Rotate(surface.Prograde);
            reading.SurfaceNormal = toVehicle.Rotate(surface.Normal);
            reading.SurfaceRadial = toVehicle.Rotate(surface.Radial);
        }

        static bool InFlight(Situation situation) =>
            situation == Situation.Flying || situation == Situation.Coasting;

        static double Finite(double value) => double.IsInfinity(value) ? double.NaN : value;
    }
}
