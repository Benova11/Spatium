using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    /// <summary>The local surface frame (X east, Y north, Z up) at places whose axes are known.</summary>
    public sealed class LocalFrameTests
    {
        const double Tolerance = 1e-12;

        BodyCatalog _catalog;
        BodyFrames _frames;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _frames = new BodyFrames(_catalog);
        }

        static void AssertClose(Vector3d actual, Vector3d expected, string what) =>
            Assert.That(Vector3d.Distance(actual, expected), Is.LessThan(Tolerance), $"{what}: {actual} vs {expected}");

        [Test]
        public void At_latitude_0_longitude_0_at_epoch_up_is_the_prime_meridian_north_is_the_pole_east_completes_the_triad()
        {
            QuaternionD local = _frames.LocalFrameToInertial(TestBodies.Earth, new GeodeticCoordinate(0, 0, 0), 0.0);

            // Body-fixed at t = 0 is the Greenwich sidereal angle (280.46°) about the pole from the equinox direction.
            Vector3d pole = TestBodies.EarthPole;
            Vector3d equinox = Vector3d.UnitX; // the Earth's body-fixed X at rotation angle 0
            double gmst = 280.46061837 * MathD.DegreesToRadians;
            Vector3d greenwich = QuaternionD.AxisAngle(pole, gmst).Rotate(equinox);

            AssertClose(local.Rotate(Vector3d.UnitZ), greenwich, "up");
            AssertClose(local.Rotate(Vector3d.UnitY), pole, "north");
            AssertClose(local.Rotate(Vector3d.UnitX), Vector3d.Cross(pole, greenwich), "east");
            AssertClose(_frames.SurfacePosition(TestBodies.Earth, new GeodeticCoordinate(0, 0, 0), 0.0) / TestBodies.EarthRadius, greenwich, "surface point");
        }

        [Test]
        public void At_the_north_pole_up_is_the_spin_axis_and_east_follows_the_rotation()
        {
            const double t = 12345.0;
            var pole = new GeodeticCoordinate(0.5 * System.Math.PI, 0, 0);
            QuaternionD local = _frames.LocalFrameToInertial(TestBodies.Earth, pole, t);
            QuaternionD bodyFixed = _frames.BodyFixedToInertial(TestBodies.Earth, t);

            AssertClose(local.Rotate(Vector3d.UnitZ), TestBodies.EarthPole, "up");
            AssertClose(local.Rotate(Vector3d.UnitX), bodyFixed.Rotate(Vector3d.UnitY), "east (toward longitude 90°)");
            AssertClose(local.Rotate(Vector3d.UnitY), bodyFixed.Rotate(-Vector3d.UnitX), "north (away from longitude 0)");
        }

        [Test]
        public void East_is_the_direction_the_ground_moves()
        {
            const double t = 5.0e5;
            var where = new GeodeticCoordinate(28.5 * MathD.DegreesToRadians, -80.56 * MathD.DegreesToRadians, 0);
            Vector3d r = _frames.SurfacePosition(TestBodies.Earth, where, t);
            Vector3d east = _frames.LocalFrameToInertial(TestBodies.Earth, where, t).Rotate(Vector3d.UnitX);
            Vector3d groundVelocity = _frames.RotationVelocityAt(TestBodies.Earth, r);

            AssertClose(groundVelocity.Normalized, east, "ω × r is due east");
            Assert.That(groundVelocity.Magnitude, Is.EqualTo(MathD.TwoPi / TestBodies.EarthSiderealDay * TestBodies.EarthRadius * System.Math.Cos(where.Latitude)).Within(1e-9));
        }
    }
}
