using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// The launch-window rule (reference mission §1.3) against its closed form: at a due-east window from latitude φ the site's right
    /// ascension and the Moon's (at the arrival) satisfy cos(α_site − α_Moon) = tan δ_Moon / tan φ, the plane's normal is the site's
    /// north (i = φ), and the Moon lies in the plane.
    /// </summary>
    public sealed class LaunchWindowCalculatorTests
    {
        const double Degree = MathD.DegreesToRadians;

        [Test]
        public void A_window_from_the_Cape_puts_the_Moon_at_arrival_in_the_due_east_plane_by_the_closed_form()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var frames = new BodyFrames(catalog);
            var ephemeris = new KeplerEphemeris(catalog, new KeplerOrbitMath());
            var windows = new LaunchWindowCalculator(catalog, frames, ephemeris);
            const double transit = 3.0 * TestBodies.Day, start = TestBodies.GameEpoch;

            Assert.That(windows.TryFindNext(TestVehicles.Cape, TestBodies.Moon, start, transit, out LaunchWindow first), Is.True);
            Assert.That(windows.TryFindNext(TestVehicles.Cape, TestBodies.Moon, first.LaunchTime + 1.0, transit, out LaunchWindow second), Is.True);
            foreach (LaunchWindow window in new[] { first, second })
            {
                // Equatorial axes: the Earth's pole, and the vernal equinox (ecliptic +X lies in the equator).
                Vector3d pole = TestBodies.EarthPole, x = Vector3d.UnitX, y = Vector3d.Cross(pole, x);
                Vector3d site = frames.SurfacePosition(TestBodies.Earth, TestVehicles.Cape.Location, window.LaunchTime).Normalized;
                Vector3d moon = ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, window.ArrivalTime).Position.Normalized;
                double alphaSite = System.Math.Atan2(Vector3d.Dot(site, y), Vector3d.Dot(site, x));
                double alphaMoon = System.Math.Atan2(Vector3d.Dot(moon, y), Vector3d.Dot(moon, x));
                double deltaMoon = System.Math.Asin(Vector3d.Dot(moon, pole));
                double phi = TestVehicles.Cape.Location.Latitude;
                TestContext.WriteLine($"lift-off +{(window.LaunchTime - start) / 3600:F3} h: α_site {alphaSite / Degree:F3}°, α_Moon {alphaMoon / Degree:F3}°, " +
                                      $"δ_Moon {deltaMoon / Degree:F3}° (reported {window.TargetDeclination / Degree:F3}°)");
                Assert.That(System.Math.Cos(alphaSite - alphaMoon), Is.EqualTo(System.Math.Tan(deltaMoon) / System.Math.Tan(phi)).Within(1e-6), "the closed form");
                Assert.That(window.TargetDeclination, Is.EqualTo(deltaMoon).Within(1e-12));
                Assert.That(window.Inclination, Is.EqualTo(phi).Within(1e-12), "due east: i = φ");
                Assert.That(Vector3d.Angle(window.PlaneNormal, pole), Is.EqualTo(phi).Within(1e-9), "the normal is the site's north: 90° − φ from the equator");
                Assert.That(System.Math.Abs(Vector3d.Dot(window.PlaneNormal, moon)), Is.LessThan(1e-7), "the Moon in the plane at the arrival");
                Assert.That(window.ArrivalTime - window.LaunchTime, Is.EqualTo(transit).Within(1e-6));
            }

            Assert.That(second.LaunchTime - first.LaunchTime, Is.InRange(0.1 * TestBodies.Day, TestBodies.Day), "two windows a day");
        }
    }
}
