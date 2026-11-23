using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// EXEC's engage-by (UX return-and-entry §4; <see cref="Spatium.Core.Planning.INodeEngageTiming"/>): built on the attitude authority's
    /// orient forecast (its accuracy is T2's <c>OrientTimeTests</c>), EXEC is refused past it with the numbers and accepted before it.
    /// </summary>
    public sealed class EngageByTests
    {
        [Test]
        public void EXEC_is_refused_after_engage_by_with_the_numbers_and_accepted_before_it()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            // Nose along +X (radial out), prograde along +Y: the burn vector is more than a 90° turn away.
            QuaternionD radial = QuaternionD.LookRotation(Vector3d.UnitX, Vector3d.UnitZ);
            VehicleState stack = sim.Factory.Create(TestLv9.UpperStack(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0)), radial, Vector3d.Zero,
                Situation.Flying));
            double nodeTime = sim.Universe.Time + 40.0;
            Spatium.Core.Planning.PlanEditResult added = sim.PlanEditor.Add(stack.Id, nodeTime);
            sim.PlanEditor.SetComponents(stack.Id, added.NodeId, 50.0, 0, 0);

            Spatium.Core.Planning.NodeEngage engage = sim.EngageTiming.Engage(stack.Id, 0);
            Assert.That(engage.Known, Is.True);
            Assert.That(engage.Angle, Is.GreaterThan(0.5 * System.Math.PI), "prograde at the node, a quarter orbit and more from the radial nose");
            Assert.That(engage.EngageBy, Is.LessThan(sim.Universe.Time), "a turn of more than 90° does not fit in 40 s less the 60 s margin");

            ProgramRefusal refusal = sim.Computer.Availability(stack.Id, FlightProgramId.Execute);
            Assert.That(refusal.Kind, Is.EqualTo(ProgramRefusalKind.TooLateToTurn));
            Assert.That(refusal.Value1, Is.EqualTo(engage.OrientTime).Within(1e-6));
            Assert.That(refusal.Value2, Is.EqualTo(engage.Ignition - sim.Universe.Time).Within(1e-6));

            sim.PlanEditor.Move(stack.Id, added.NodeId, sim.Universe.Time + 3600.0);
            Assert.That(sim.Computer.Availability(stack.Id, FlightProgramId.Execute).IsAvailable, Is.True, "an hour ahead it fits");
        }

    }
}
