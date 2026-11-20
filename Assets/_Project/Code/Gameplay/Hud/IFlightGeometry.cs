using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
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
    /// The HUD's derived orbit and attitude figures, in one place. Interim: computed here through <c>IOrbitMath</c> and
    /// <c>IBodyFrames</c> until Core's <c>IOrbitReader</c> lands (Sprint 1 T5) — then this implementation becomes a thin
    /// adapter over it and nothing else in the HUD changes.
    /// </summary>
    public interface IFlightGeometry
    {
        FlightGeometryReading Read(IVehicleReader vehicle, double time);
    }
}
