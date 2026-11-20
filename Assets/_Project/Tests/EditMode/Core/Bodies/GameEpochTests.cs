using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    /// <summary>
    /// The sky at the game's start date (2031-03-18 14:40 UTC = <see cref="TestBodies.GameEpoch"/>) against published
    /// values: the Moon where the almanac has it, the Earth turned to its rotation angle, the Sun where it stands over
    /// the pad. Mean elements, no nutation/aberration/ΔT, hence the tolerances.
    /// </summary>
    public sealed class GameEpochTests
    {
        const double Deg = MathD.DegreesToRadians;
        const double T0 = TestBodies.GameEpoch;

        BodyCatalog _catalog;
        BodyFrames _frames;
        IEphemeris _ephemeris;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _frames = new BodyFrames(_catalog);
            _ephemeris = new KeplerEphemeris(_catalog, new KeplerOrbitMath());
        }

        [Test]
        public void Moon_is_at_ecliptic_longitude_300_degrees_at_the_game_epoch()
        {
            Vector3d moon = _ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, T0).Position;
            double longitude = MathD.WrapTwoPi(System.Math.Atan2(moon.Y, moon.X));
            Assert.That(longitude, Is.EqualTo(300.0 * Deg).Within(3.0 * Deg));
        }

        [Test]
        public void New_moon_falls_on_2031_03_23_within_a_day()
        {
            // Published new moon 2031-03-22/23 (around midnight UTC): elongation (Moon − Sun ecliptic longitude) crosses 0.
            double newMoon = double.NaN;
            double previous = Elongation(T0);
            for (double t = T0 + 600; t < T0 + 10 * TestBodies.Day; t += 600)
            {
                double current = Elongation(t);
                if (previous < 0 && current >= 0)
                {
                    newMoon = t;
                    break;
                }

                previous = current;
            }

            double expected = T0 + (4.0 + 9.0 / 24 + 20.0 / 1440) * TestBodies.Day; // 2031-03-23 00:00 UTC
            Assert.That(newMoon, Is.EqualTo(expected).Within(1.0 * TestBodies.Day));
        }

        [Test]
        public void Moon_keeps_its_near_side_to_the_Earth_for_ten_years()
        {
            // Synchronous rotation at the Kepler period: the sub-Earth longitude only librates (optical libration in
            // longitude 2e ≈ 6.3° plus the inclination term), never drifts.
            double worst = 0;
            for (double t = T0; t < T0 + 3652.5 * TestBodies.Day; t += 0.37 * TestBodies.Day)
            {
                Vector3d earthFromMoon = -_ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, t).Position;
                GeodeticCoordinate subEarth = _frames.ToGeodetic(TestBodies.Moon, earthFromMoon, t);
                worst = System.Math.Max(worst, System.Math.Abs(subEarth.Longitude));
            }

            Assert.That(worst, Is.LessThan(8.0 * Deg));
        }

        [Test]
        public void Earth_rotation_angle_matches_the_IERS_ERA_at_the_game_epoch()
        {
            // ERA = 2π(0.7790572733 + 1.00273781191135448·d), d = days since J2000. The body frame's zero-angle X is the
            // J2000 equinox (pole × ecliptic north), so the angle of body +X from it is the ERA of this fixed frame.
            double d = T0 / TestBodies.Day;
            double era = MathD.WrapTwoPi(MathD.TwoPi * (0.7790572733 + 1.00273781191135448 * d));
            Vector3d bodyX = _frames.BodyFixedToInertial(TestBodies.Earth, T0).Rotate(Vector3d.UnitX);
            Vector3d pole = TestBodies.EarthPole;
            Vector3d zeroX = Vector3d.Cross(pole, Vector3d.UnitZ).Normalized;
            Vector3d zeroY = Vector3d.Cross(pole, zeroX);
            double angle = MathD.WrapTwoPi(System.Math.Atan2(Vector3d.Dot(bodyX, zeroY), Vector3d.Dot(bodyX, zeroX)));

            Assert.That(MathD.WrapPi(angle - era), Is.EqualTo(0).Within(0.01 * Deg));
        }

        [Test]
        public void Sun_stands_40_degrees_above_the_pad_at_the_game_epoch()
        {
            // 28.5° N, 80.56° W at 14:40 UTC (09:40 local mean time) on 2031-03-18: elevation 39.8° (almanac).
            var pad = new GeodeticCoordinate(28.5 * Deg, -80.56 * Deg, 0);
            Vector3d up = _frames.LocalFrameToInertial(TestBodies.Earth, pad, T0).Rotate(Vector3d.UnitZ);
            Vector3d toSun = -_ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Sun, T0).Position;
            double elevation = System.Math.Asin(Vector3d.Dot(up, toSun.Normalized));

            Assert.That(elevation, Is.EqualTo(39.8 * Deg).Within(0.3 * Deg));
        }

        /// <summary>Moon minus Sun geocentric ecliptic longitude, wrapped to (−π, π].</summary>
        double Elongation(double t)
        {
            Vector3d moon = _ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, t).Position;
            Vector3d sun = _ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Earth, t).Position;
            return MathD.WrapPi(System.Math.Atan2(moon.Y, moon.X) - System.Math.Atan2(sun.Y, sun.X));
        }
    }
}
