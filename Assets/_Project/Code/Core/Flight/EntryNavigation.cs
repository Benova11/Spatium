using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>What the ENTRY program sees of the vehicle each step (air-relative, SI, rad; ground figures to its target).</summary>
    public readonly struct EntryNavigationState
    {
        public EntryNavigationState(double altitude, double airSpeed, Vector3d airDirection, double flightPathAngle, double drag, double lift,
            double sensed, double rangeToGo, double headingError, double crossrange, double bank, double shieldAngle, double radius, double dynamicPressure,
            GeodeticCoordinate below, double heading)
        {
            Below = below;
            Heading = heading;
            DynamicPressure = dynamicPressure;
            Altitude = altitude;
            AirSpeed = airSpeed;
            AirDirection = airDirection;
            FlightPathAngle = flightPathAngle;
            Drag = drag;
            Lift = lift;
            Sensed = sensed;
            RangeToGo = rangeToGo;
            HeadingError = headingError;
            Crossrange = crossrange;
            Bank = bank;
            ShieldAngle = shieldAngle;
            Radius = radius;
        }

        public double Altitude { get; }
        public double AirSpeed { get; }

        /// <summary>The air-relative velocity's unit vector (inertial axes).</summary>
        public Vector3d AirDirection { get; }

        /// <summary>The air-relative flight-path angle, rad.</summary>
        public double FlightPathAngle { get; }

        /// <summary>The sensed acceleration along −v_rel (drag) and across it (lift), and its magnitude, m/s².</summary>
        public double Drag { get; }

        public double Lift { get; }
        public double Sensed { get; }

        /// <summary>The great-circle distance from the point below to the target, m.</summary>
        public double RangeToGo { get; }

        /// <summary>The target's bearing less the air-relative heading, rad in (−π, π] (+ target to the right).</summary>
        public double HeadingError { get; }

        /// <summary>The target's cross-track distance from the great circle along the heading, m (+ right).</summary>
        public double Crossrange { get; }

        /// <summary>The measured bank (the lift direction's), rad; NaN without lift.</summary>
        public double Bank { get; }

        /// <summary>The heat shield's (−Z) angle from the air-relative flow, rad.</summary>
        public double ShieldAngle { get; }

        /// <summary>The distance from the body's centre, m.</summary>
        public double Radius { get; }

        /// <summary>The dynamic pressure, Pa.</summary>
        public double DynamicPressure { get; }

        /// <summary>The point below (body-fixed).</summary>
        public GeodeticCoordinate Below { get; }

        /// <summary>The air-relative heading, rad from north toward east.</summary>
        public double Heading { get; }
    }

    /// <summary>Reads <see cref="EntryNavigationState"/> for the ENTRY program.</summary>
    public interface IEntryNavigation
    {
        EntryNavigationState Read(IVehicleReader vehicle, double targetLatitude, double targetLongitude, double now);
    }

    /// <summary>
    /// The reference <see cref="IEntryNavigation"/>: the air-relative flow from the flight conditions; the sensed (non-gravitational)
    /// acceleration split along and across it (no thrust in entry); the target's range, bearing and cross-track on the sphere in the
    /// body-fixed frame (local east/north/up at the point below); the bank as <see cref="BankGeometry"/> measures it.
    /// </summary>
    public sealed class EntryNavigation : IEntryNavigation
    {
        readonly IFlightConditions _conditions;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;

        public EntryNavigation(IFlightConditions conditions, IBodyFrames frames, IBodyCatalog bodies)
        {
            _conditions = conditions;
            _frames = frames;
            _bodies = bodies;
        }

        public EntryNavigationState Read(IVehicleReader vehicle, double targetLatitude, double targetLongitude, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            FlightConditions flight = _conditions.For(body, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            Vector3d air = flight.AirSpeed > 0 ? flight.AirVelocity / flight.AirSpeed : vehicle.Velocity.Normalized;
            Vector3d up = vehicle.Position.Normalized;
            double gamma = System.Math.Asin(MathD.Clamp(Vector3d.Dot(up, air), -1, 1));
            Vector3d sensed = vehicle.ProperAcceleration;
            double drag = -Vector3d.Dot(sensed, air);
            Vector3d across = sensed + air * drag;
            double bank = BankGeometry.BankOf(vehicle.Position, air, across);

            double radius = _bodies.Get(body).Radius;
            GeodeticCoordinate where = _frames.ToGeodetic(body, vehicle.Position, now);
            QuaternionD local = _frames.LocalFrameToInertial(body, where, now);
            Vector3d east = local.Rotate(Vector3d.UnitX), north = local.Rotate(Vector3d.UnitY);
            Vector3d target = _frames.SurfacePosition(body, new GeodeticCoordinate(targetLatitude, targetLongitude, 0), now).Normalized;
            double angle = Vector3d.Angle(up, target);
            double heading = System.Math.Atan2(Vector3d.Dot(air, east), Vector3d.Dot(air, north));
            double bearing = System.Math.Atan2(Vector3d.Dot(target, east), Vector3d.Dot(target, north));
            double error = MathD.WrapPi(bearing - heading);
            double crossrange = radius * System.Math.Asin(MathD.Clamp(System.Math.Sin(angle) * System.Math.Sin(error), -1, 1));
            double shield = Vector3d.Angle(vehicle.Attitude.Rotate(-Vector3d.UnitZ), air);
            return new EntryNavigationState(flight.Altitude, flight.AirSpeed, air, gamma, drag, across.Magnitude, sensed.Magnitude, angle * radius, error,
                crossrange, bank, shield, vehicle.Position.Magnitude, flight.DynamicPressure,
                where, heading);
        }
    }
}
