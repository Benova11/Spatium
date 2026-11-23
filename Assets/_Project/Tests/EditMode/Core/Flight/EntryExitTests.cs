using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The coast after a skip-out (S5 T8, gate-4 B2): an exit eastward over the equator at 7.6 km/s, γ +3°, made inertial with the Earth's
    /// rotation, returns to the interface after the Kepler time of the ellipse it leaves on — P − 2·t(ν), from Kepler's equation by hand.
    /// </summary>
    public sealed class EntryExitTests
    {
        [Test]
        public void A_skip_out_returns_after_the_Kepler_time_of_its_ellipse()
        {
            CelestialBodyDefinition earth = TestBodies.CreateCatalog().Get(TestBodies.Earth);
            double speed = 7600.0, gamma = 3.0 * MathD.DegreesToRadians;

            double coast = EntryExit.CoastToNextEntry(earth, new KeplerOrbitMath(), speed, gamma, 0.0, 0.5 * System.Math.PI);

            double mu = earth.GravitationalParameter, r = earth.Radius + earth.Atmosphere.Entry.InterfaceAltitude;
            double vr = speed * System.Math.Sin(gamma), vt = speed * System.Math.Cos(gamma) + MathD.TwoPi / earth.SiderealRotationPeriod * r;
            double energy = 0.5 * (vr * vr + vt * vt) - mu / r, a = -mu / (2 * energy), h = r * vt;
            double e = System.Math.Sqrt(1 + 2 * energy * h * h / (mu * mu));
            double nu = System.Math.Acos((h * h / (mu * r) - 1) / e);
            double ecc = 2 * System.Math.Atan(System.Math.Sqrt((1 - e) / (1 + e)) * System.Math.Tan(nu / 2));
            double meanAnomaly = ecc - e * System.Math.Sin(ecc), n = System.Math.Sqrt(mu / (a * a * a));
            double expected = (MathD.TwoPi - 2 * meanAnomaly) / n;
            Assert.That(coast, Is.EqualTo(expected).Within(1e-3).Percent);
        }
    }
}
