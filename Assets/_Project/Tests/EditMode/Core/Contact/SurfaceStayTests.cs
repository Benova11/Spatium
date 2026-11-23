using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// The SURFACE block's read-out (UX return-and-entry §5.1): on the Moon the Earth's phase is the complement of the Moon's phase seen
    /// from the Earth (the two phase angles are supplementary, up to the parallax of one lunar radius), and the Sun moves
    /// about half a degree an hour.
    /// </summary>
    public sealed class SurfaceStayTests
    {
        [Test]
        public void On_the_Moon_the_Earths_phase_is_the_complement_of_the_Moons_and_the_Sun_crawls()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            var site = new GeodeticCoordinate(0.0, 0.4, 0.0);
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), TestBodies.Moon, site, QuaternionD.Identity, 0.5, Vector3d.Zero);
            sim.StepUntil(() => lander.Situation == Situation.Landed, 2000);
            Assert.That(sim.Stay.TryGet(lander.Id, out SurfaceStayReadout stay), Is.True);

            double t = sim.Universe.Time;
            Vector3d moon = sim.Ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, t).Position;
            Vector3d sun = sim.Ephemeris.StateRelativeTo(sim.Catalog.Root, TestBodies.Earth, t).Position;
            double moonPhase = 0.5 * (1 + System.Math.Cos(Vector3d.Angle(sun - moon, -moon)));
            TestContext.WriteLine($"Earth phase {stay.ParentPhase:F3} (waxing {stay.ParentWaxing}), Moon phase {moonPhase:F3}; Sun {stay.SunElevation / MathD.DegreesToRadians:F1}° " +
                                  $"rate {stay.SunElevationRate / MathD.DegreesToRadians * 3600:F2} deg/h, Earth {stay.ParentElevation / MathD.DegreesToRadians:F1}° az {stay.ParentAzimuth / MathD.DegreesToRadians:F0}");
            Assert.That(stay.Parent, Is.EqualTo(TestBodies.Earth));
            Assert.That(stay.ParentPhase + moonPhase, Is.EqualTo(1.0).Within(0.01));
            Assert.That(System.Math.Abs(stay.SunElevationRate), Is.LessThan(0.6 * MathD.DegreesToRadians / 3600.0), "the Sun crawls: ~0.5 deg/h at most");
            Assert.That(stay.Latitude, Is.EqualTo(0.0).Within(1e-3));
            Assert.That(stay.Longitude, Is.EqualTo(0.4).Within(1e-3));
            Assert.That(stay.LandedFor, Is.GreaterThanOrEqualTo(0.0));
        }
    }
}
