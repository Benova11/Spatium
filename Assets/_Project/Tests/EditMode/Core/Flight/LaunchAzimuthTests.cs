using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The launch azimuth for a target inclination (S7 T1): spherical trigonometry of the ground track's first point, cos i = cos φ·sin β_i, then
    /// the surface's eastward speed taken out of the insertion velocity. From the Cape (φ = 28.5°, v_rot = 408.6 m/s) to 200 km (v_o = 7784 m/s).
    /// </summary>
    public sealed class LaunchAzimuthTests
    {
        const double Latitude = 28.5 * MathD.DegreesToRadians;
        const double Rotation = 408.6;
        const double Orbital = 7784.3;

        [TestCase(28.5)]
        [TestCase(51.6)]
        [TestCase(90.0)]
        [TestCase(97.4)]
        public void The_inertial_azimuth_puts_the_plane_at_the_inclination(double inclinationDegrees)
        {
            double i = inclinationDegrees * MathD.DegreesToRadians;
            double inertial = LaunchAzimuth.InertialForInclination(i, Latitude);
            Assert.That(System.Math.Cos(Latitude) * System.Math.Sin(inertial), Is.EqualTo(System.Math.Cos(i)).Within(1e-12));
        }

        [Test]
        public void Due_east_is_the_latitude_and_polar_is_due_north_less_the_surface_speed()
        {
            Assert.That(LaunchAzimuth.ForInclination(Latitude, Latitude, Rotation, Orbital), Is.EqualTo(0.5 * System.Math.PI).Within(1e-12));
            // Polar: β_i = 0, so the flown azimuth leans west by atan(v_rot / v_o) = 3.005°.
            Assert.That(LaunchAzimuth.ForInclination(0.5 * System.Math.PI, Latitude, Rotation, Orbital) * MathD.RadiansToDegrees,
                Is.EqualTo(-System.Math.Atan(Rotation / Orbital) * MathD.RadiansToDegrees).Within(1e-9));
        }

        [TestCase(51.6)]
        [TestCase(90.0)]
        [TestCase(97.4)]
        public void The_flown_azimuth_is_the_inverse_of_the_rotating_body_correction(double inclinationDegrees)
        {
            double i = inclinationDegrees * MathD.DegreesToRadians;
            double flown = LaunchAzimuth.ForInclination(i, Latitude, Rotation, Orbital);
            Assert.That(LaunchAzimuth.Inertial(flown, Rotation, Orbital), Is.EqualTo(LaunchAzimuth.InertialForInclination(i, Latitude)).Within(1e-12));
        }

        [Test]
        public void An_inclination_under_the_latitude_is_not_reached_directly() =>
            Assert.That(LaunchAzimuth.ForInclination(10 * MathD.DegreesToRadians, Latitude, Rotation, Orbital), Is.NaN);
    }
}
