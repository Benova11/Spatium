using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// After a predicted exit through the interface (S5 T8, UX §9.2's warning): the coast back to it. The exit's air-relative speed, flight-path
    /// angle, latitude and heading are made inertial with the body's rotation (east += Ω·r·cos φ), and the two-body conic from there gives the
    /// time to fall back through the interface radius. NaN when the coast does not return (escape, or no atmosphere's interface).
    /// </summary>
    public static class EntryExit
    {
        /// <summary>From the exit to the next interface crossing, s.</summary>
        public static double CoastToNextEntry(CelestialBodyDefinition body, IOrbitMath orbits, double speed, double flightPathAngle, double latitude, double heading)
        {
            if (!body.Atmosphere.Entry.Exists || double.IsNaN(speed))
            {
                return double.NaN;
            }

            double r = body.Radius + body.Atmosphere.Entry.InterfaceAltitude;
            double omega = body.SiderealRotationPeriod > 0 ? MathD.TwoPi / body.SiderealRotationPeriod : 0.0;
            double up = speed * System.Math.Sin(flightPathAngle), horizontal = speed * System.Math.Cos(flightPathAngle);
            double north = horizontal * System.Math.Cos(heading), east = horizontal * System.Math.Sin(heading) + omega * r * System.Math.Cos(latitude);
            var exit = new StateVector(new Vector3d(r, 0, 0), new Vector3d(up, System.Math.Sqrt(north * north + east * east), 0));
            return orbits.TryGetTimeToRadius(exit, body.GravitationalParameter, r, RadialDirection.Inward, out double coast) ? coast : double.NaN;
        }
    }
}
