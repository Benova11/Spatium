using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    /// <summary>
    /// γ at Earth's entry interface (121.9 km) for a return arriving at 10.98 km/s, against the vacuum perigee it would have
    /// (T10 table, astrodynamics review; corridor −7.4° … −5.2° ≈ perigee 12–68 km, NASA TN D-6725).
    /// </summary>
    public sealed class EntryCorridorTests
    {
        [TestCase(0.0, -7.8)]
        [TestCase(12.0, -7.4)]
        [TestCase(20.0, -7.1)]
        [TestCase(37.0, -6.5)]
        [TestCase(50.0, -6.0)]
        [TestCase(68.0, -5.2)]
        [TestCase(100.0, -3.3)]
        [TestCase(120.0, -1.0)]
        public void Entry_angle_from_the_vacuum_perigee(double perigeeKm, double expectedDegrees)
        {
            const double mu = TestBodies.EarthMu, radius = TestBodies.EarthRadius;
            double interface_ = radius + 121_900.0, speed = 10_980.0;
            double energy = 0.5 * speed * speed - mu / interface_;
            double perigee = radius + perigeeKm * 1000.0;
            double momentum = perigee * System.Math.Sqrt(2.0 * (energy + mu / perigee));

            double gamma = EntryCorridor.FlightPathAngle(mu, energy, momentum, interface_);

            Assert.That(gamma * MathD.RadiansToDegrees, Is.EqualTo(expectedDegrees).Within(0.1));
        }

        [Test]
        public void A_perigee_above_the_interface_never_reaches_it()
        {
            const double mu = TestBodies.EarthMu, radius = TestBodies.EarthRadius;
            double energy = 0.5 * 10_980.0 * 10_980.0 - mu / (radius + 121_900.0);
            double perigee = radius + 130_000.0;
            double momentum = perigee * System.Math.Sqrt(2.0 * (energy + mu / perigee));

            Assert.That(EntryCorridor.FlightPathAngle(mu, energy, momentum, radius + 121_900.0), Is.NaN);
        }
    }
}
