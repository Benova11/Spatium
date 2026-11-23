using NUnit.Framework;
using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// The clearance ahead (S5 T8, the airless ascent's CLR row): on a coast toward periapsis over smooth ground the least clearance is the
    /// periapsis altitude (vis-viva: an ellipse of 200 × 600 km), met when the conic says, and its range the arc flown to it.
    /// </summary>
    public sealed class TerrainClearanceTests
    {
        [Test]
        public void Coasting_toward_periapsis_the_least_clearance_is_the_periapsis_altitude_when_it_comes()
        {
            var sim = TestSimulation.Earth();
            double mu = TestBodies.EarthMu, rp = TestBodies.EarthRadius + 200e3, ra = TestBodies.EarthRadius + 600e3;
            double vp = System.Math.Sqrt(mu * (2 / rp - 2 / (rp + ra)));
            // At periapsis over the equator 30 s from now, so start the coast 30 s before it.
            var periapsis = new StateVector(new Vector3d(0, -rp, 0), new Vector3d(vp, 0, 0));
            StateVector start = sim.OrbitMath.Propagate(periapsis, mu, -30.0);
            VehicleState vehicle = sim.Spawn(TestParts.SingleStage(), start.Position, start.Velocity, QuaternionD.Identity, Situation.Coasting);
            var clearance = new TerrainClearance(sim.UniverseReader, sim.Catalog, sim.Frames, sim.Terrain, sim.OrbitMath);

            Assert.That(clearance.TryGetAhead(vehicle.Id, 60.0, 2.0, out ClearanceAhead ahead), Is.True);

            Assert.That(ahead.Least, Is.EqualTo(200e3).Within(1.0), "the periapsis altitude");
            Assert.That(ahead.Time, Is.EqualTo(30.0).Within(1e-9), "at the periapsis");
            Assert.That(ahead.Range, Is.EqualTo(TestBodies.EarthRadius * Vector3d.Angle(start.Position, periapsis.Position)).Within(1.0), "the arc flown to it");
        }
    }
}
