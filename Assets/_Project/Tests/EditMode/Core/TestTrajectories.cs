using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core
{
    /// <summary>Hand-built Earth-frame departure states for gravity and prediction tests.</summary>
    public static class TestTrajectories
    {
        /// <summary>200 km parking-orbit radius.</summary>
        public const double ParkingRadius = TestBodies.EarthRadius + 200_000.0;

        /// <summary>
        /// A Hohmann-like translunar injection from a 200 km parking orbit in the Moon's orbital plane: the burn
        /// point is opposite where the Moon will be at <paramref name="arrivalTime"/>, and apogee is the Moon's
        /// distance then plus <paramref name="apogeeOffset"/> (negative passes inside the Moon's orbit). Returns
        /// the post-burn state; the burn is ≈ 3.13 km/s prograde.
        /// </summary>
        public static StateVector TranslunarInjection(IEphemeris ephemeris, double arrivalTime, double apogeeOffset, out double burnTime)
        {
            const double mu = TestBodies.EarthMu;
            StateVector moon = ephemeris.StateRelativeToParent(TestBodies.Moon, arrivalTime);
            Vector3d normal = Vector3d.Cross(moon.Position, moon.Velocity).Normalized;
            Vector3d burnDirection = -moon.Position.Normalized;

            double apogee = moon.Position.Magnitude + apogeeOffset;
            double a = 0.5 * (ParkingRadius + apogee);
            burnTime = arrivalTime - System.Math.PI * System.Math.Sqrt(a * a * a / mu);

            double speed = System.Math.Sqrt(mu * (2.0 / ParkingRadius - 1.0 / a));
            return new StateVector(burnDirection * ParkingRadius, Vector3d.Cross(normal, burnDirection) * speed);
        }

        /// <summary>
        /// A hyperbolic departure (v∞ ≈ 3.3 km/s) from the 200 km parking radius, starting over the pole of the
        /// Moon's orbit so it stays far from the Moon.
        /// </summary>
        public static StateVector Escape(IEphemeris ephemeris, double time)
        {
            StateVector moon = ephemeris.StateRelativeToParent(TestBodies.Moon, time);
            Vector3d up = Vector3d.Cross(moon.Position, moon.Velocity).Normalized;
            return new StateVector(up * ParkingRadius, moon.Position.Normalized * 11_500.0);
        }
    }
}
