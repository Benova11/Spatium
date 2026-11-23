using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// <see cref="IFlightGeometry"/> over Core's <see cref="IOrbitReader"/>: orbit shape, local flight read-out and the
    /// vehicle-frame directions come from the reader; this adds the local east/north/up in the vehicle frame (from
    /// <see cref="IBodyFrames.LocalFrameToInertial"/>), the time to the surface, and NaN for figures that do not apply
    /// (open orbit, on the ground). Allocation-free.
    /// </summary>
    public sealed class FlightGeometry : IFlightGeometry
    {
        readonly IOrbitReader _orbits;
        readonly IOrbitMath _orbitMath;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;

        public FlightGeometry(IOrbitReader orbits, IOrbitMath orbitMath, IBodyFrames frames, IBodyCatalog bodies)
        {
            _orbits = orbits;
            _orbitMath = orbitMath;
            _frames = frames;
            _bodies = bodies;
        }

        public FlightGeometryReading Read(IVehicleReader vehicle, double time)
        {
            var reading = new FlightGeometryReading
            {
                ApoapsisAltitude = double.NaN, PeriapsisAltitude = double.NaN, TimeToApoapsis = double.NaN,
                TimeToPeriapsis = double.NaN, Inclination = double.NaN, Period = double.NaN, TimeToImpact = double.NaN,
            };

            if (!_orbits.TryGet(vehicle.Id, out OrbitReadout readout))
            {
                reading.Altitude = reading.SpeedOrbital = reading.SpeedSurface = reading.VerticalSpeed = double.NaN;
                reading.Mach = reading.DynamicPressure = reading.AngleOfAttack = reading.MaxDynamicPressure = double.NaN;
                return reading;
            }

            CelestialBodyDefinition body = _bodies.Get(readout.ReferenceBody);
            LocalFlightReadout local = readout.Local;
            reading.BodyRadius = body.Radius;
            reading.AtmosphereHeight = body.Atmosphere.Height;
            reading.Altitude = local.Altitude;
            reading.SpeedOrbital = local.OrbitalSpeed;
            reading.SpeedSurface = local.SurfaceSpeed;
            reading.VerticalSpeed = local.VerticalSpeed;
            reading.Angles = new AttitudeAngles(local.Heading, local.Pitch, local.Roll);
            reading.AirDensity = local.Air.Air.Density;
            reading.Mach = local.Air.Mach;
            reading.DynamicPressure = local.Air.DynamicPressure;
            reading.AngleOfAttack = local.Air.AngleOfAttack;
            reading.MaxDynamicPressure = local.MaxDynamicPressure.DynamicPressure;
            reading.MaxDynamicPressureTime = local.MaxDynamicPressure.Time;

            if (InFlight(vehicle.Situation))
            {
                ReadOrbit(readout.Orbit, vehicle.State, body, ref reading);
            }

            ReadAxes(vehicle, readout, time, ref reading);
            return reading;
        }

        void ReadOrbit(OrbitShape orbit, StateVector state, CelestialBodyDefinition body, ref FlightGeometryReading reading)
        {
            reading.ClosedOrbit = orbit.IsClosed;
            reading.PeriapsisAltitude = orbit.PeriapsisAltitude;
            reading.TimeToPeriapsis = Finite(orbit.TimeToPeriapsis);
            reading.Inclination = orbit.Inclination;
            reading.ApoapsisAltitude = Finite(orbit.ApoapsisAltitude);
            reading.TimeToApoapsis = Finite(orbit.TimeToApoapsis);
            reading.Period = Finite(orbit.Period);

            // "Impact in" is when the trajectory actually meets the surface, not the time to periapsis.
            if (orbit.PeriapsisAltitude < 0
                && _orbitMath.TryGetTimeToRadius(state, body.GravitationalParameter, body.Radius, RadialDirection.Inward, out double impact))
            {
                reading.TimeToImpact = impact;
            }
        }

        void ReadAxes(IVehicleReader vehicle, in OrbitReadout readout, double time, ref FlightGeometryReading reading)
        {
            GeodeticCoordinate where = _frames.ToGeodetic(readout.ReferenceBody, vehicle.Position, time);
            QuaternionD toVehicle = vehicle.Attitude.Inverse * _frames.LocalFrameToInertial(readout.ReferenceBody, where, time);
            reading.East = toVehicle.Rotate(Vector3d.UnitX);
            reading.North = toVehicle.Rotate(Vector3d.UnitY);
            reading.Up = toVehicle.Rotate(Vector3d.UnitZ);

            reading.OrbitalPrograde = readout.OrbitalDirections.Prograde;
            reading.OrbitalNormal = readout.OrbitalDirections.Normal;
            reading.OrbitalRadial = readout.OrbitalDirections.Radial;
            reading.SurfacePrograde = readout.SurfaceDirections.Prograde;
            reading.SurfaceNormal = readout.SurfaceDirections.Normal;
            reading.SurfaceRadial = readout.SurfaceDirections.Radial;
        }

        static bool InFlight(Situation situation) => situation == Situation.Flying || situation == Situation.Coasting;

        static double Finite(double value) => double.IsInfinity(value) ? double.NaN : value;
    }
}
