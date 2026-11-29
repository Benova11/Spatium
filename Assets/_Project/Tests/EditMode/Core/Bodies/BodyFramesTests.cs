using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    public sealed class BodyFramesTests
    {
        const double Deg = MathD.DegreesToRadians;

        BodyCatalog _catalog;
        IBodyFrames _frames;
        IEphemeris _ephemeris;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _frames = new BodyFrames(_catalog);
            _ephemeris = new KeplerEphemeris(_catalog, new KeplerOrbitMath());
        }

        [Test]
        public void Equator_point_moves_east_at_465_m_per_s_and_returns_after_a_sidereal_day()
        {
            const double t = 3.0e6;
            var origin = new GeodeticCoordinate(0, 0, 0);
            Vector3d r = _frames.SurfacePosition(TestBodies.Earth, origin, t);
            Vector3d v = _frames.RotationVelocityAt(TestBodies.Earth, r);

            // ωR = 2π · 6 378 136.6 / 86 164.0905 ≈ 465.10 m/s.
            Assert.That(v.Magnitude, Is.EqualTo(465.10).Within(0.01));

            // The rotation velocity is the time derivative of the surface point, and it points east (pole × r).
            Vector3d ahead = _frames.SurfacePosition(TestBodies.Earth, origin, t + 0.5);
            Vector3d behind = _frames.SurfacePosition(TestBodies.Earth, origin, t - 0.5);
            Assert.That(Vector3d.Distance(ahead - behind, v) / v.Magnitude, Is.LessThan(1e-6));
            Assert.That(Vector3d.Dot(v, Vector3d.Cross(TestBodies.EarthPole, r)), Is.GreaterThan(0));

            Vector3d nextDay = _frames.SurfacePosition(TestBodies.Earth, origin, t + TestBodies.EarthSiderealDay);
            Assert.That(Vector3d.Distance(r, nextDay), Is.LessThan(1e-4));
        }

        [TestCase(0.0, 0.0, 0.0, 0.0)]
        [TestCase(51.4778, -0.0015, 45.0, 1.0e5)]
        [TestCase(-33.9, 151.2, 120.0, 4.4e8)]
        [TestCase(28.5729, -80.6490, 3.0e5, -2.0e7)]
        [TestCase(89.9, 179.9, 1.0e3, 7.0e6)]
        public void Geodetic_coordinates_round_trip(double latDeg, double lonDeg, double altitude, double time)
        {
            var where = new GeodeticCoordinate(latDeg * Deg, lonDeg * Deg, altitude);
            GeodeticCoordinate back = _frames.ToGeodetic(TestBodies.Earth, _frames.SurfacePosition(TestBodies.Earth, where, time), time);

            Assert.That(back.Latitude, Is.EqualTo(where.Latitude).Within(1e-12));
            Assert.That(back.Longitude, Is.EqualTo(where.Longitude).Within(1e-11));
            Assert.That(back.Altitude, Is.EqualTo(where.Altitude).Within(1e-6));
        }

        [Test]
        public void Sun_is_south_of_the_equator_in_January_and_north_after_the_March_equinox()
        {
            // Published apparent declination of the Sun: 2000-01-01 12:00 ≈ −23.03°, June solstice
            // 2000-06-21 01:48 UT (t ≈ 171.575 d) ≈ +23.44°. Mean elements, no nutation/aberration: ±0.3°.
            Assert.That(SunDeclination(0.0), Is.EqualTo(-23.03 * Deg).Within(0.3 * Deg));
            Assert.That(SunDeclination(171.575 * TestBodies.Day), Is.EqualTo(23.44 * Deg).Within(0.3 * Deg));
            Assert.That(SunDeclination(355.5 * TestBodies.Day), Is.EqualTo(-23.44 * Deg).Within(0.3 * Deg)); // Dec solstice
        }

        [Test]
        public void At_J2000_noon_the_Sun_is_over_the_Greenwich_meridian()
        {
            // 12:00 TT on 2000-01-01: the equation of time (−3.3 min) and ΔT put the subsolar point < 1.5° from lon 0.
            Vector3d toSun = -_ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Sun, 0.0).Position;
            GeodeticCoordinate subsolar = _frames.ToGeodetic(TestBodies.Earth, toSun.Normalized * TestBodies.EarthRadius, 0.0);

            Assert.That(subsolar.Longitude, Is.EqualTo(0.0).Within(1.5 * Deg));
            Assert.That(subsolar.Latitude, Is.EqualTo(-23.03 * Deg).Within(0.3 * Deg));
        }

        double SunDeclination(double time)
        {
            Vector3d toSun = -_ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Sun, time).Position;
            Vector3d pole = _frames.BodyFixedToInertial(TestBodies.Earth, time).Rotate(Vector3d.UnitZ);
            return System.Math.Asin(Vector3d.Dot(toSun.Normalized, pole));
        }

        /// <summary>The batch form (gate-4 S5) is the single query for every point, bit for bit, leaves the rest of the buffer alone and allocates nothing.</summary>
        [Test]
        public void A_batch_of_surface_positions_is_the_single_query_and_allocates_nothing()
        {
            const double time = TestBodies.GameEpoch + 12345.0;
            var points = new System.Collections.Generic.List<GeodeticCoordinate>
            {
                new GeodeticCoordinate(0, 0, 0), new GeodeticCoordinate(0.5, -1.3, 120.0), new GeodeticCoordinate(-1.2, 3.0, 550e3),
                new GeodeticCoordinate(System.Math.PI / 2, 0.7, 0),
            };
            var positions = new Vector3d[points.Count + 1];
            var untouched = new Vector3d(1, 2, 3);
            positions[points.Count] = untouched;
            _frames.SurfacePositions(TestBodies.Earth, points, time, positions);
            _frames.SurfacePositions(TestBodies.Earth, points, time, positions);

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            _frames.SurfacePositions(TestBodies.Earth, points, time, positions);
            Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

            for (int i = 0; i < points.Count; i++)
            {
                Assert.That(positions[i], Is.EqualTo(_frames.SurfacePosition(TestBodies.Earth, points[i], time)), $"point {i}");
            }

            Assert.That(positions[points.Count], Is.EqualTo(untouched));
            Assert.That(() => _frames.SurfacePositions(TestBodies.Earth, points, time, new Vector3d[points.Count - 1]), Throws.ArgumentException);
        }
    }
}
