using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>Heading, pitch and roll of a vehicle against its local horizon frame, radians (as Core's orbit reader reads them).</summary>
    public readonly struct AttitudeAngles
    {
        public AttitudeAngles(double heading, double pitch, double roll)
        {
            Heading = heading;
            Pitch = pitch;
            Roll = roll;
        }

        /// <summary>Azimuth of the nose from north towards east, [0, 2π).</summary>
        public double Heading { get; }

        /// <summary>Elevation of the nose above the local horizon, [−π/2, π/2].</summary>
        public double Pitch { get; }

        /// <summary>Rotation about the nose, positive rolled right, [−π, π).</summary>
        public double Roll { get; }
    }

    /// <summary>
    /// Orbit and attitude figures of one vehicle at one instant (SI, radians). NaN marks a figure that does not apply
    /// (open orbit, landed). Vectors marked "vehicle frame" are unit directions in the vehicle's axes.
    /// </summary>
    public struct FlightGeometryReading
    {
        public double Altitude;
        public double BodyRadius;
        public double AtmosphereHeight;
        public double SpeedOrbital;
        public double SpeedSurface;
        public double VerticalSpeed;

        public double ApoapsisAltitude;
        public double PeriapsisAltitude;
        public double TimeToApoapsis;
        public double TimeToPeriapsis;
        public double Inclination;
        public double Period;
        public bool ClosedOrbit;

        /// <summary>Seconds until the trajectory meets the reference radius (NaN when it does not).</summary>
        public double TimeToImpact;

        /// <summary>Air density at the vehicle, kg/m³ (0 in vacuum).</summary>
        public double AirDensity;

        /// <summary>Air-relative speed over the speed of sound (0 in vacuum).</summary>
        public double Mach;

        /// <summary>q = ½ρ·v_air², Pa.</summary>
        public double DynamicPressure;

        /// <summary>Total angle of attack, rad (0 when not moving through air).</summary>
        public double AngleOfAttack;

        /// <summary>The flight's highest dynamic pressure so far, Pa.</summary>
        public double MaxDynamicPressure;

        /// <summary>When <see cref="MaxDynamicPressure"/> was reached, s (simulation time).</summary>
        public double MaxDynamicPressureTime;

        public AttitudeAngles Angles;

        /// <summary>Local east, north and up, vehicle frame.</summary>
        public Vector3d East;
        public Vector3d North;
        public Vector3d Up;

        /// <summary>Prograde, normal and radial-out of the orbital (inertial) velocity, vehicle frame.</summary>
        public Vector3d OrbitalPrograde;
        public Vector3d OrbitalNormal;
        public Vector3d OrbitalRadial;

        /// <summary>Prograde, normal and radial-out of the surface-relative velocity, vehicle frame.</summary>
        public Vector3d SurfacePrograde;
        public Vector3d SurfaceNormal;
        public Vector3d SurfaceRadial;
    }

    /// <summary>
    /// The HUD's view of the vehicle's orbit and attitude: an adapter over Core's <c>IOrbitReader</c> (the one home of
    /// these values), adding only what the HUD needs on top — the local axes in the vehicle frame for the ball, the
    /// time to reach the surface, and NaN where a figure does not apply.
    /// </summary>
    public interface IFlightGeometry
    {
        FlightGeometryReading Read(IVehicleReader vehicle, double time);
    }
}
