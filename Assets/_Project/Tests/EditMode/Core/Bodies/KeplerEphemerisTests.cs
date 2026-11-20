using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    public sealed class KeplerEphemerisTests
    {
        const double Deg = MathD.DegreesToRadians;
        const double SiderealYear = 365.256363004 * TestBodies.Day;
        const double SiderealMonth = 27.321661 * TestBodies.Day;

        BodyCatalog _catalog;
        IEphemeris _ephemeris;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _ephemeris = new KeplerEphemeris(_catalog, new KeplerOrbitMath());
        }

        [Test]
        public void Earth_stays_about_one_AU_from_the_Sun_and_returns_after_a_sidereal_year()
        {
            for (double t = 0; t < SiderealYear; t += 10 * TestBodies.Day)
            {
                double au = _ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Sun, t).Position.Magnitude / TestBodies.AstronomicalUnit;
                Assert.That(au, Is.InRange(0.9832, 1.0168), $"t={t}"); // perihelion/aphelion
            }

            Vector3d start = _ephemeris.StateRelativeToParent(TestBodies.Earth, 0).Position;
            Vector3d after = _ephemeris.StateRelativeToParent(TestBodies.Earth, SiderealYear).Position;
            // Mean elements reproduce the sidereal year to ~1e-5: within 1e-4 AU (≈ 1 h of motion).
            Assert.That(Vector3d.Distance(start, after) / TestBodies.AstronomicalUnit, Is.LessThan(1e-4));
        }

        [Test]
        public void Moon_period_from_its_elements_is_the_sidereal_month()
        {
            CelestialBodyDefinition moon = _catalog.Get(TestBodies.Moon);
            double mu = TestBodies.EarthMu + TestBodies.MoonMu;
            double period = new KeplerOrbitMath().Period(moon.Orbit, mu);

            // a = 384 400 km is the conventional mean distance, a little under the true mean semi-major axis
            // (384 748 km), so the period lands 0.14 % short of 27.3217 d.
            Assert.That(period, Is.EqualTo(SiderealMonth).Within(0.2).Percent);

            Vector3d start = _ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, 0).Position;
            Vector3d after = _ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, period).Position;
            Assert.That(Vector3d.Distance(start, after), Is.LessThan(1e-3));
        }

        [Test]
        public void Relative_states_compose_through_the_hierarchy()
        {
            const double t = 1.234e7;
            StateVector moonFromSun = _ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Sun, t);
            StateVector earthFromSun = _ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Sun, t);
            StateVector sunFromMoon = _ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Moon, t);
            StateVector moonFromEarth = _ephemeris.StateRelativeToParent(TestBodies.Moon, t);

            Assert.That(Vector3d.Distance(moonFromSun.Position - earthFromSun.Position, moonFromEarth.Position), Is.LessThan(1e-3));
            Assert.That(Vector3d.Distance(moonFromSun.Position, -sunFromMoon.Position), Is.LessThan(1e-3));
        }

        [Test]
        public void Moon_distance_spans_perigee_to_apogee_and_its_orbit_is_inclined_to_the_ecliptic()
        {
            double maxLatitude = 0;
            for (double t = 0; t < SiderealMonth; t += 0.25 * TestBodies.Day)
            {
                Vector3d r = _ephemeris.StateRelativeToParent(TestBodies.Moon, t).Position;
                Assert.That(r.Magnitude, Is.InRange(3.844e8 * (1 - 0.0549) - 1, 3.844e8 * (1 + 0.0549) + 1));
                maxLatitude = System.Math.Max(maxLatitude, System.Math.Asin(r.Z / r.Magnitude));
            }

            Assert.That(maxLatitude, Is.EqualTo(5.145 * Deg).Within(0.05 * Deg));
        }
    }
}
